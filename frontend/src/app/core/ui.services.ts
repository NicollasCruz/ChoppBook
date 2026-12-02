import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, signal } from '@angular/core';
import { ApiProblem } from './models';

/** Alterna entre modo claro e escuro (persistido no navegador). */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  readonly dark = signal(document.documentElement.classList.contains('dark'));

  toggle(): void {
    const dark = !this.dark();
    this.dark.set(dark);
    document.documentElement.classList.toggle('dark', dark);
    localStorage.setItem('choppbook.theme', dark ? 'dark' : 'light');
  }
}

export interface Toast {
  id: number;
  kind: 'success' | 'error' | 'info';
  message: string;
}

/** Notificações rápidas de feedback das ações do usuário. */
@Injectable({ providedIn: 'root' })
export class ToastService {
  readonly toasts = signal<Toast[]>([]);
  private nextId = 1;

  success(message: string): void {
    this.push('success', message);
  }
  info(message: string): void {
    this.push('info', message);
  }
  error(errorOrMessage: unknown, fallback = 'Não foi possível concluir a ação.'): void {
    this.push('error', typeof errorOrMessage === 'string' ? errorOrMessage : errorMessage(errorOrMessage, fallback));
  }
  dismiss(id: number): void {
    this.toasts.update((list) => list.filter((t) => t.id !== id));
  }

  private push(kind: Toast['kind'], message: string): void {
    const id = this.nextId++;
    this.toasts.update((list) => [...list.slice(-3), { id, kind, message }]);
    setTimeout(() => this.dismiss(id), kind === 'error' ? 6500 : 4000);
  }
}

/** Extrai a mensagem (em português) de um ProblemDetails retornado pela API. */
export function errorMessage(error: unknown, fallback = 'Não foi possível concluir a ação.'): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) return 'Não foi possível conectar ao servidor. Verifique sua conexão.';
    if (error.status === 429) return 'Muitas tentativas em pouco tempo. Aguarde um minuto e tente novamente.';
    const problem = error.error as ApiProblem | null;
    if (problem?.title) return problem.title;
  }
  return fallback;
}

export interface ConfirmOptions {
  title: string;
  message: string;
  confirmText?: string;
  cancelText?: string;
  danger?: boolean;
  /** Itens opcionais exibidos em lista (ex.: resumo da cédula). */
  details?: string[];
}

interface ConfirmState extends ConfirmOptions {
  resolve: (value: boolean) => void;
}

/** Diálogo de confirmação baseado em Promise. */
@Injectable({ providedIn: 'root' })
export class ConfirmService {
  readonly state = signal<ConfirmState | null>(null);

  ask(options: ConfirmOptions): Promise<boolean> {
    return new Promise((resolve) => this.state.set({ ...options, resolve }));
  }

  close(result: boolean): void {
    const current = this.state();
    this.state.set(null);
    current?.resolve(result);
  }
}
