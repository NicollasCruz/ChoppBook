import { HttpBackend, HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, finalize, map, shareReplay, tap } from 'rxjs';
import { AuthResponse, User } from './models';

interface StoredSession {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  user: User;
}

const STORAGE_KEY = 'choppbook.session';

/**
 * Sessão do usuário (JWT + refresh token). As chamadas de autenticação usam um HttpClient
 * sem interceptors para evitar ciclos durante a renovação do token.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = new HttpClient(inject(HttpBackend));
  private readonly router = inject(Router);
  private readonly session = signal<StoredSession | null>(this.load());
  private refreshInFlight: Observable<string> | null = null;

  readonly user = computed(() => this.session()?.user ?? null);
  readonly isAuthenticated = computed(() => this.session() !== null);
  readonly isAdmin = computed(() => this.user()?.role === 'Admin');

  get accessToken(): string | null {
    return this.session()?.accessToken ?? null;
  }

  login(email: string, password: string): Observable<User> {
    return this.http.post<AuthResponse>('/api/auth/login', { email, password }).pipe(
      tap((r) => this.store(r)),
      map((r) => r.user),
    );
  }

  register(name: string, email: string, password: string): Observable<User> {
    return this.http.post<AuthResponse>('/api/auth/register', { name, email, password }).pipe(
      tap((r) => this.store(r)),
      map((r) => r.user),
    );
  }

  forgotPassword(email: string): Observable<unknown> {
    return this.http.post('/api/auth/forgot-password', { email });
  }

  resetPassword(email: string, token: string, newPassword: string): Observable<unknown> {
    return this.http.post('/api/auth/reset-password', { email, token, newPassword });
  }

  /** Renova o access token. Requisições simultâneas compartilham a mesma renovação. */
  refresh(): Observable<string> {
    const current = this.session();
    if (!current) throw new Error('Sem sessão.');

    this.refreshInFlight ??= this.http
      .post<AuthResponse>('/api/auth/refresh', { refreshToken: current.refreshToken })
      .pipe(
        tap((r) => this.store(r)),
        map((r) => r.accessToken),
        finalize(() => (this.refreshInFlight = null)),
        shareReplay(1),
      );
    return this.refreshInFlight;
  }

  /** Token válido para o SignalR (renova se estiver perto de expirar). */
  async validAccessToken(): Promise<string> {
    const current = this.session();
    if (!current) return '';
    const expiresAt = new Date(current.accessTokenExpiresAt).getTime();
    if (expiresAt - Date.now() > 30_000) return current.accessToken;
    return new Promise((resolve) => this.refresh().subscribe({ next: resolve, error: () => resolve('') }));
  }

  updateUser(user: User): void {
    const current = this.session();
    if (!current) return;
    this.persist({ ...current, user });
  }

  logout(redirect = true): void {
    const current = this.session();
    if (current) {
      this.http.post('/api/auth/logout', { refreshToken: current.refreshToken }).subscribe({ error: () => {} });
    }
    this.persist(null);
    if (redirect) this.router.navigate(['/login']);
  }

  private store(r: AuthResponse): void {
    this.persist({
      accessToken: r.accessToken,
      accessTokenExpiresAt: r.accessTokenExpiresAt,
      refreshToken: r.refreshToken,
      user: r.user,
    });
  }

  private persist(value: StoredSession | null): void {
    this.session.set(value);
    if (value) localStorage.setItem(STORAGE_KEY, JSON.stringify(value));
    else localStorage.removeItem(STORAGE_KEY);
  }

  private load(): StoredSession | null {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      return raw ? (JSON.parse(raw) as StoredSession) : null;
    } catch {
      return null;
    }
  }
}
