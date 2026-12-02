import { Injectable, inject } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { Observable, Subject, filter } from 'rxjs';
import { AuthService } from './auth.service';

/**
 * Conexão SignalR com o hub de seleções. O servidor envia apenas o Id da seleção alterada;
 * as telas recarregam os dados pela API (que aplica as regras de visibilidade).
 */
@Injectable({ providedIn: 'root' })
export class RealtimeService {
  private readonly auth = inject(AuthService);
  private readonly changes = new Subject<string>();
  private connection: HubConnection | null = null;

  /** Emite sempre que qualquer seleção mudar. */
  readonly anySelectionChanged$ = this.changes.asObservable();

  selectionChanged(selectionId: string): Observable<string> {
    return this.changes.pipe(filter((id) => id === selectionId));
  }

  async start(): Promise<void> {
    if (this.connection) return;

    this.connection = new HubConnectionBuilder()
      .withUrl('/hubs/selections', { accessTokenFactory: () => this.auth.validAccessToken() })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.Warning)
      .build();

    this.connection.on('selectionChanged', (payload: { selectionId: string }) =>
      this.changes.next(payload.selectionId),
    );

    try {
      await this.connection.start();
    } catch {
      // Tempo real é um aprimoramento: a aplicação segue funcionando sem ele.
      setTimeout(() => this.restart(), 10000);
    }
  }

  async stop(): Promise<void> {
    const connection = this.connection;
    this.connection = null;
    if (connection && connection.state !== HubConnectionState.Disconnected) await connection.stop();
  }

  private async restart(): Promise<void> {
    if (!this.auth.isAuthenticated()) return;
    await this.stop();
    await this.start();
  }
}
