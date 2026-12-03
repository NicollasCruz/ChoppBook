import { ChangeDetectionStrategy, Component, computed, input, model, signal } from '@angular/core';

const STAR_PATH = 'M12 2.5l2.9 6 6.6.9-4.8 4.6 1.2 6.5L12 17.4l-5.9 3.1 1.2-6.5-4.8-4.6 6.6-.9z';

export const RATING_LABELS = ['', 'Não gostei', 'Razoável', 'Bom', 'Muito bom', 'Excelente'];

/** Formata a nota geral no padrão brasileiro ("4,5"). */
export const formatRating = (value: number | null | undefined) =>
  value == null ? '—' : value.toLocaleString('pt-BR', { minimumFractionDigits: 1, maximumFractionDigits: 1 });

/** Estrelas somente leitura; aceita notas fracionadas (preenchimento parcial). */
@Component({
  selector: 'app-stars',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'inline-flex items-center', role: 'img', '[attr.aria-label]': 'label()' },
  template: `
    @for (fill of fills(); track $index) {
      <svg [attr.width]="size()" [attr.height]="size()" viewBox="0 0 24 24" aria-hidden="true" class="shrink-0">
        <path [attr.d]="path" class="fill-cocoa/15 dark:fill-paper/15" />
        @if (fill > 0) {
          <path [attr.d]="path" class="fill-amber-brand" [style.clip-path]="'inset(0 ' + (100 - fill) + '% 0 0)'" />
        }
      </svg>
    }
  `,
})
export class StarsComponent {
  readonly value = input<number | null | undefined>(0);
  readonly size = input(16);
  readonly path = STAR_PATH;

  readonly fills = computed(() => {
    const v = Math.max(0, Math.min(5, this.value() ?? 0));
    return [0, 1, 2, 3, 4].map((i) => Math.round(Math.max(0, Math.min(1, v - i)) * 100));
  });
  readonly label = computed(() =>
    this.value() == null ? 'Sem avaliações' : `Nota ${formatRating(this.value())} de 5`,
  );
}

/** Seletor de nota de 1 a 5 estrelas (grupo de rádio acessível por teclado). */
@Component({
  selector: 'app-star-input',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex items-center gap-3">
      <div class="flex" role="radiogroup" aria-label="Sua nota" (mouseleave)="hover.set(0)">
        @for (star of stars; track star) {
          <button type="button" role="radio" class="rounded-md p-0.5 transition hover:scale-110 focus-visible:outline-2 focus-visible:outline-amber-brand"
                  [attr.aria-checked]="value() === star" [attr.aria-label]="star + (star === 1 ? ' estrela' : ' estrelas') + ' — ' + labels[star]"
                  [attr.tabindex]="(value() || 1) === star ? 0 : -1"
                  (mouseenter)="hover.set(star)" (click)="value.set(star)" (keydown)="onKey($event)">
            <svg width="34" height="34" viewBox="0 0 24 24" aria-hidden="true">
              <path [attr.d]="path" [class]="star <= shown() ? 'fill-amber-brand' : 'fill-cocoa/15 dark:fill-paper/15'" />
            </svg>
          </button>
        }
      </div>
      <span class="text-sm font-medium" [class]="shown() ? 'text-amber-deep dark:text-amber-soft' : 'muted'">
        {{ shown() ? labels[shown()] : 'Escolha de 1 a 5 estrelas' }}
      </span>
    </div>
  `,
})
export class StarInputComponent {
  readonly value = model(0);
  readonly hover = signal(0);
  readonly stars = [1, 2, 3, 4, 5];
  readonly labels = RATING_LABELS;
  readonly path = STAR_PATH;
  readonly shown = computed(() => this.hover() || this.value());

  onKey(event: KeyboardEvent): void {
    const delta = { ArrowRight: 1, ArrowUp: 1, ArrowLeft: -1, ArrowDown: -1 }[event.key];
    if (!delta) return;
    event.preventDefault();
    const next = Math.max(1, Math.min(5, (this.value() || 0) + delta));
    this.value.set(next);
    const group = (event.target as HTMLElement).parentElement;
    (group?.children[next - 1] as HTMLElement | undefined)?.focus();
  }
}
