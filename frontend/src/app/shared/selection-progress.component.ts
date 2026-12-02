import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { STATUS_LABELS, STATUS_STEPS } from '../core/format';
import { SelectionDetail } from '../core/models';
import { IconComponent } from './icon.component';
import { ProgressBarComponent } from './ui.components';

/** Etapas da seleção + barras de progresso de indicações e votos. */
@Component({
  selector: 'app-selection-progress',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent, ProgressBarComponent],
  host: { class: 'block' },
  template: `
    @if (selection().status !== 'Cancelled') {
      <ol class="flex items-center" aria-label="Etapas da seleção">
        @for (step of steps; track step; let i = $index; let last = $last) {
          <li class="flex items-center" [class.flex-1]="!last">
            <span class="flex h-7 w-7 shrink-0 items-center justify-center rounded-full text-xs font-bold transition"
                  [class]="i < currentIndex() ? 'bg-amber-brand text-white' : i === currentIndex() ? 'bg-cocoa text-paper ring-4 ring-amber-brand/25 dark:bg-paper dark:text-cocoa' : 'bg-cocoa/10 text-cocoa/50 dark:bg-white/10 dark:text-paper/40'"
                  [title]="labels[step]">
              @if (i < currentIndex()) { <app-icon name="check" [size]="14" [stroke]="3" /> } @else { {{ i + 1 }} }
            </span>
            @if (!last) {
              <span class="mx-1 h-0.5 flex-1 rounded" [class]="i < currentIndex() ? 'bg-amber-brand' : 'bg-cocoa/10 dark:bg-white/10'"></span>
            }
          </li>
        }
      </ol>
      <p class="mt-2 text-sm font-medium">Etapa atual: <span class="text-amber-brand">{{ labels[selection().status] }}</span></p>
    }
    <div class="mt-4 grid gap-4 sm:grid-cols-2">
      <app-progress-bar label="Indicações recebidas" [value]="selection().progress.nominated" [total]="selection().progress.participants" />
      <app-progress-bar label="Votos registrados" [value]="selection().progress.voted" [total]="selection().progress.participants" />
    </div>
  `,
})
export class SelectionProgressComponent {
  readonly selection = input.required<SelectionDetail>();
  readonly steps = STATUS_STEPS;
  readonly labels = STATUS_LABELS;
  readonly currentIndex = computed(() =>
    this.selection().status === 'Finished' ? STATUS_STEPS.length : STATUS_STEPS.indexOf(this.selection().status),
  );
}
