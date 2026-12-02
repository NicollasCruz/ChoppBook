import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { ApiService } from '../../core/api.service';
import { MONTHS } from '../../core/format';
import { Statistics } from '../../core/models';
import { ToastService } from '../../core/ui.services';
import { BarChartComponent, BarDatum } from '../../shared/bar-chart.component';
import { IconComponent } from '../../shared/icon.component';
import { AvatarComponent, EmptyStateComponent, PageHeaderComponent, SkeletonComponent } from '../../shared/ui.components';

@Component({
  selector: 'app-statistics-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, IconComponent, PageHeaderComponent, SkeletonComponent, BarChartComponent, AvatarComponent, EmptyStateComponent],
  template: `
    <app-page-header title="Estatísticas do clube" eyebrow="Números" subtitle="Um retrato das leituras e da participação de todos." />

    @if (stats(); as s) {
      <!-- Indicadores -->
      <div class="grid grid-cols-2 gap-3 sm:gap-4 lg:grid-cols-5">
        @for (k of kpis(); track k.label) {
          <div class="card p-4 sm:p-5 animate-fade-up">
            <span class="flex h-9 w-9 items-center justify-center rounded-xl bg-amber-soft text-amber-deep dark:bg-amber-brand/15 dark:text-amber-soft">
              <app-icon [name]="k.icon" [size]="18" />
            </span>
            <p class="mt-3 font-serif text-3xl font-semibold tabular-nums">{{ k.value | number: '1.0-1' }}</p>
            <p class="muted text-sm">{{ k.label }}</p>
          </div>
        }
      </div>

      @if (s.totalSelectedBooks === 0) {
        <app-empty-state class="mt-8" icon="chart" title="Ainda sem dados" message="As estatísticas aparecem depois que a primeira seleção for finalizada." />
      } @else {
        <div class="mt-6 grid gap-6 lg:grid-cols-2">
          <section class="card p-6" aria-labelledby="top-nominator">
            <h2 id="top-nominator" class="section-title">Indicações vencedoras por membro</h2>
            <p class="muted mb-5 text-sm">Quem mais emplacou livros escolhidos pelo clube.</p>
            @if (s.topWinningNominators[0]; as top) {
              <div class="mb-5 flex items-center gap-3 rounded-xl bg-amber-soft/50 p-3 dark:bg-amber-brand/10">
                <app-icon name="trophy" class="text-amber-deep dark:text-amber-soft" />
                <p class="text-sm"><strong>{{ top.name }}</strong> lidera com {{ top.count }} {{ top.count === 1 ? 'indicação vencedora' : 'indicações vencedoras' }}.</p>
              </div>
            }
            <app-bar-chart [data]="nominatorsChart()" ariaLabel="Indicações vencedoras por membro" />
          </section>

          <section class="card p-6" aria-labelledby="authors">
            <h2 id="authors" class="section-title">Autores mais selecionados</h2>
            <p class="muted mb-5 text-sm">Quantidade de livros escolhidos por autor.</p>
            <app-bar-chart [data]="authorsChart()" ariaLabel="Autores mais selecionados" />
          </section>

          <section class="card p-6" aria-labelledby="pages">
            <h2 id="pages" class="section-title">Páginas por leitura</h2>
            <p class="muted mb-5 text-sm">Tamanho de cada livro escolhido, em ordem cronológica.</p>
            <app-bar-chart [data]="pagesChart()" ariaLabel="Páginas por leitura" [format]="pagesFormat" />
          </section>

          <section class="card p-6" aria-labelledby="participation">
            <h2 id="participation" class="section-title">Taxa de participação</h2>
            <p class="muted mb-5 text-sm">Indicações e votos enviados nas seleções finalizadas de que o membro participou.</p>
            <ul class="space-y-3">
              @for (m of s.participation; track m.userId) {
                <li class="flex items-center gap-3">
                  <app-avatar [name]="m.name" [url]="m.profileImageUrl" [size]="32" />
                  <div class="min-w-0 flex-1">
                    <div class="flex justify-between text-sm">
                      <span class="truncate font-medium">{{ m.name }}</span>
                      <span class="font-semibold tabular-nums">{{ m.participationRate | number: '1.0-1' }}%</span>
                    </div>
                    <div class="mt-1 h-2 overflow-hidden rounded-full bg-cocoa/[0.06] dark:bg-white/[0.06]"
                         [title]="m.nominated + ' indicações e ' + m.voted + ' votos em ' + m.selections + ' seleções'">
                      <div class="h-full rounded-full bg-amber-brand/80 transition-[width] duration-700" [style.width.%]="m.participationRate"></div>
                    </div>
                    <p class="muted mt-0.5 text-xs">{{ m.nominated }} indicações · {{ m.voted }} votos · {{ m.selections }} seleções</p>
                  </div>
                </li>
              }
            </ul>
          </section>
        </div>
      }
    } @else {
      <app-skeleton variant="page" [count]="3" />
    }
  `,
})
export class StatisticsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  readonly stats = signal<Statistics | null>(null);
  readonly pagesFormat = (v: number) => `${v} p.`;

  readonly kpis = computed(() => {
    const s = this.stats();
    if (!s) return [];
    return [
      { label: 'Livros selecionados', value: s.totalSelectedBooks, icon: 'books' },
      { label: 'Páginas lidas', value: s.totalPages, icon: 'book' },
      { label: 'Média de páginas', value: s.averagePages, icon: 'chart' },
      { label: 'Indicações feitas', value: s.totalNominations, icon: 'sparkles' },
      { label: 'Votos registrados', value: s.totalVotes, icon: 'vote' },
    ];
  });

  readonly nominatorsChart = computed<BarDatum[]>(() =>
    (this.stats()?.topWinningNominators ?? []).map((n, i) => ({ label: n.name, value: n.count, highlight: i === 0, detail: `${n.count} vitória(s)` })),
  );
  readonly authorsChart = computed<BarDatum[]>(() =>
    (this.stats()?.topAuthors ?? []).map((a) => ({ label: a.name, value: a.count, detail: `${a.count} livro(s)` })),
  );
  readonly pagesChart = computed<BarDatum[]>(() =>
    (this.stats()?.pagesByBook ?? []).map((b) => ({
      label: b.book.title,
      value: b.book.pageCount,
      detail: `${MONTHS[b.referenceMonth - 1]}/${b.referenceYear}`,
    })),
  );

  ngOnInit(): void {
    this.api.statistics().subscribe({ next: (s) => this.stats.set(s), error: (e) => this.toast.error(e) });
  }
}
