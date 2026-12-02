import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';

export interface BarDatum {
  label: string;
  value: number;
  /** Texto exibido no tooltip (detalhes do item). */
  detail?: string;
  /** Destaca a barra (ex.: livro vencedor) com o tom mais forte da mesma série. */
  highlight?: boolean;
}

/**
 * Gráfico de barras horizontais de série única (um só matiz âmbar, sem legenda — o título
 * do cartão nomeia a série). Barras finas com ponta arredondada, rótulo de valor em tinta de
 * texto e tooltip ao passar o mouse/focar. Inclui tabela acessível para leitores de tela.
 */
@Component({
  selector: 'app-bar-chart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <div class="space-y-2.5" role="img" [attr.aria-label]="ariaLabel()">
      @for (d of data(); track d.label + $index; let i = $index) {
        <div class="group relative grid grid-cols-[minmax(0,9rem)_1fr_auto] items-center gap-3 sm:grid-cols-[minmax(0,12rem)_1fr_auto]"
             tabindex="0" (mouseenter)="hover.set(i)" (mouseleave)="hover.set(null)" (focus)="hover.set(i)" (blur)="hover.set(null)">
          <span class="truncate text-sm" [title]="d.label">{{ d.label }}</span>
          <span class="relative h-3 rounded-r bg-cocoa/[0.06] dark:bg-white/[0.06]">
            <span class="absolute inset-y-0 left-0 rounded-r transition-[width] duration-700 ease-out"
                  [class]="d.highlight ? 'bg-amber-deep dark:bg-amber-brand' : 'bg-amber-brand/80 dark:bg-amber-brand/60'"
                  [class.opacity-100]="hover() === i"
                  [style.width.%]="widthOf(d.value)"></span>
          </span>
          <span class="min-w-12 text-right text-sm font-semibold tabular-nums">{{ format()(d.value) }}</span>
          @if (hover() === i && d.detail) {
            <span class="pointer-events-none absolute -top-9 left-1/3 z-10 rounded-lg bg-cocoa px-2.5 py-1.5 text-xs whitespace-nowrap text-paper shadow-lg dark:bg-paper dark:text-cocoa">
              {{ d.label }} · {{ d.detail }}
            </span>
          }
        </div>
      }
    </div>
    <table class="sr-only">
      <caption>{{ ariaLabel() }}</caption>
      <tbody>
        @for (d of data(); track d.label + $index) {
          <tr><th scope="row">{{ d.label }}</th><td>{{ format()(d.value) }}</td><td>{{ d.detail }}</td></tr>
        }
      </tbody>
    </table>
  `,
})
export class BarChartComponent {
  readonly data = input<BarDatum[]>([]);
  readonly ariaLabel = input('Gráfico de barras');
  readonly format = input<(v: number) => string>((v) => String(v));
  readonly max = input<number | null>(null);
  readonly hover = signal<number | null>(null);

  private readonly maxValue = computed(() => this.max() ?? Math.max(1, ...this.data().map((d) => d.value)));
  widthOf = (v: number) => (v <= 0 ? 0 : Math.max(1.5, (v / this.maxValue()) * 100));
}
