import { ChangeDetectionStrategy, Component, HostListener, inject } from '@angular/core';
import { ConfirmService, ToastService } from '../core/ui.services';
import { IconComponent } from './icon.component';

/** Toasts de feedback e diálogo de confirmação globais. */
@Component({
  selector: 'app-overlays',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    <div class="pointer-events-none fixed inset-x-0 bottom-20 z-[60] flex flex-col items-center gap-2 px-4 lg:bottom-6 lg:items-end lg:pr-6"
         aria-live="polite">
      @for (t of toasts.toasts(); track t.id) {
        <div class="pointer-events-auto flex w-full max-w-sm items-start gap-3 rounded-xl px-4 py-3 text-sm font-medium shadow-xl animate-fade-up"
             [class]="t.kind === 'error' ? 'bg-red-700 text-white' : t.kind === 'success' ? 'bg-cocoa text-paper dark:bg-paper dark:text-cocoa' : 'bg-white text-cocoa dark:bg-graphite-soft dark:text-paper'"
             role="status">
          <app-icon [name]="t.kind === 'error' ? 'alert' : t.kind === 'success' ? 'check' : 'info'" [size]="18" />
          <span class="flex-1">{{ t.message }}</span>
          <button type="button" class="opacity-70 hover:opacity-100" (click)="toasts.dismiss(t.id)" aria-label="Fechar">
            <app-icon name="x" [size]="16" />
          </button>
        </div>
      }
    </div>

    @if (confirm.state(); as s) {
      <div class="fixed inset-0 z-[70] flex items-end justify-center bg-black/50 p-4 backdrop-blur-sm sm:items-center"
           (click)="confirm.close(false)">
        <div class="card w-full max-w-md p-6 animate-fade-up" role="dialog" aria-modal="true" [attr.aria-label]="s.title"
             (click)="$event.stopPropagation()">
          <h2 class="text-xl font-semibold">{{ s.title }}</h2>
          <p class="muted mt-2 text-sm">{{ s.message }}</p>
          @if (s.details?.length) {
            <ol class="mt-4 space-y-2">
              @for (d of s.details; track $index) {
                <li class="flex items-center gap-3 rounded-lg bg-paper px-3 py-2 text-sm dark:bg-graphite">
                  <span class="flex h-6 w-6 items-center justify-center rounded-full bg-amber-brand text-xs font-bold text-white">{{ $index + 1 }}</span>
                  {{ d }}
                </li>
              }
            </ol>
          }
          <div class="mt-6 flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
            <button type="button" class="btn-secondary" (click)="confirm.close(false)">{{ s.cancelText ?? 'Cancelar' }}</button>
            <button type="button" [class]="s.danger ? 'btn-danger' : 'btn-primary'" (click)="confirm.close(true)">
              {{ s.confirmText ?? 'Confirmar' }}
            </button>
          </div>
        </div>
      </div>
    }
  `,
})
export class OverlaysComponent {
  readonly toasts = inject(ToastService);
  readonly confirm = inject(ConfirmService);

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.confirm.state()) this.confirm.close(false);
  }
}
