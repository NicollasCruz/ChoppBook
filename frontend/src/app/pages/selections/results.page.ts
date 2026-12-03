import { ChangeDetectionStrategy, Component, OnDestroy, OnInit, computed, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import confetti from 'canvas-confetti';
import { ApiService } from '../../core/api.service';
import { formatDate, monthYear } from '../../core/format';
import { RankingEntry, SelectionResults } from '../../core/models';
import { ToastService } from '../../core/ui.services';
import { BarChartComponent, BarDatum } from '../../shared/bar-chart.component';
import { IconComponent } from '../../shared/icon.component';
import { AvatarComponent, BookCoverComponent, PageHeaderComponent, SkeletonComponent } from '../../shared/ui.components';

@Component({
  selector: 'app-results-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, IconComponent, PageHeaderComponent, BookCoverComponent, AvatarComponent, SkeletonComponent, BarChartComponent],
  template: `
    @if (results(); as r) {
      @if (suspense()) {
        <!-- Momento de suspense antes da revelação -->
        <div class="fixed inset-0 z-50 flex flex-col items-center justify-center bg-cocoa text-paper">
          <div class="flex items-end gap-1.5" aria-hidden="true">
            @for (h of [60, 84, 48, 92, 70]; track $index) {
              <div class="w-5 animate-pulse rounded-t-sm bg-amber-brand" [style.height.px]="h" [style.animation-delay.ms]="$index * 120"></div>
            }
          </div>
          <p class="mt-8 font-serif text-3xl sm:text-4xl">E o livro escolhido é...</p>
          <button type="button" class="mt-8 text-sm text-paper/60 underline" (click)="reveal()">Pular</button>
        </div>
      }

      <app-page-header title="Resultado da votação" [eyebrow]="r.title + ' · ' + monthYear(r.referenceMonth, r.referenceYear)"
                       [backLink]="'/selections/' + r.selectionId" backLabel="Voltar para a seleção"
                       [subtitle]="r.ballotsCount + ' cédulas · ' + r.totalPoints + ' pontos distribuídos · apurado em ' + fmt(r.finishedAt)" />

      <!-- Vencedor -->
      <section class="card relative overflow-hidden p-6 sm:p-10" aria-labelledby="winner">
        <div class="absolute -top-24 -right-24 h-72 w-72 rounded-full bg-amber-brand/20 blur-3xl"></div>
        <div class="absolute -bottom-24 -left-24 h-72 w-72 rounded-full bg-amber-brand/10 blur-3xl"></div>
        <div class="relative flex flex-col items-center gap-8 text-center sm:flex-row sm:text-left">
          <div class="w-44 shrink-0 sm:w-52" [class.animate-pop]="revealed()">
            <app-book-cover [url]="r.winner.book.coverImageUrl" [title]="r.winner.book.title" [author]="r.winner.book.author" [width]="208" />
          </div>
          <div class="animate-fade-up">
            <p class="inline-flex items-center gap-1.5 rounded-full bg-amber-brand px-3 py-1 text-xs font-bold tracking-wide text-white uppercase">
              <app-icon name="crown" [size]="14" /> Livro escolhido
            </p>
            <h2 id="winner" class="mt-3 text-4xl font-semibold sm:text-5xl">{{ r.winner.book.title }}</h2>
            <p class="muted mt-1 text-lg">{{ r.winner.book.author }} · {{ r.winner.book.pageCount }} páginas</p>
            <div class="mt-5 flex flex-wrap items-center justify-center gap-6 sm:justify-start">
              <div>
                <p class="font-serif text-5xl font-semibold text-amber-brand tabular-nums">{{ r.winner.totalPoints }}</p>
                <p class="muted text-xs uppercase">pontos ({{ r.winner.pointsPercentage }}%)</p>
              </div>
              <div class="text-left">
                <p class="muted text-xs uppercase">Indicado por</p>
                <div class="mt-1 flex flex-wrap gap-2">
                  @for (n of r.winner.nominators; track n.id) {
                    <span class="flex items-center gap-1.5 text-sm font-medium"><app-avatar [name]="n.name" [url]="n.profileImageUrl" [size]="26" /> {{ n.name }}</span>
                  }
                </div>
              </div>
            </div>
            @if (r.tieBrokenByDraw) {
              <p class="mt-4 inline-flex items-center gap-2 rounded-xl bg-paper px-3 py-2 text-sm dark:bg-graphite">
                <app-icon name="shuffle" [size]="16" class="text-amber-brand" />
                Empate em todos os critérios — vencedor definido por sorteio registrado no servidor.
              </p>
            }
          </div>
        </div>
      </section>

      <!-- Pódio -->
      @if (podium().length) {
        <section class="mt-8" aria-labelledby="podium">
          <h2 id="podium" class="section-title mb-4">Pódio</h2>
          <div class="grid grid-cols-3 items-end gap-3 sm:gap-6">
            @for (p of podium(); track p.book.id) {
              <div class="flex flex-col items-center text-center animate-fade-up">
                <app-book-cover class="w-16 sm:w-24" [url]="p.book.coverImageUrl" [title]="p.book.title" [author]="p.book.author" [width]="96" />
                <p class="mt-2 line-clamp-2 text-xs font-semibold sm:text-sm">{{ p.book.title }}</p>
                <p class="muted text-xs">{{ p.totalPoints }} pts</p>
                <div class="mt-2 flex w-full items-start justify-center rounded-t-xl pt-2 font-serif text-2xl font-semibold text-white"
                     [class]="p.position === 1 ? 'bg-amber-brand' : p.position === 2 ? 'bg-cocoa-soft' : 'bg-cocoa'"
                     [style.height.px]="p.position === 1 ? 120 : p.position === 2 ? 88 : 64">
                  {{ p.position }}º
                </div>
              </div>
            }
          </div>
        </section>
      }

      <div class="mt-8 grid gap-6 lg:grid-cols-5">
        <!-- Gráfico -->
        <section class="card p-6 lg:col-span-2" aria-labelledby="chart-title">
          <h2 id="chart-title" class="section-title">Pontuação por livro</h2>
          <p class="muted mb-5 text-sm">Total de pontos recebidos (1º = 3, 2º = 2, 3º = 1).</p>
          <app-bar-chart [data]="chartData()" ariaLabel="Pontuação por livro" [format]="pointsFormat" />
        </section>

        <!-- Ranking completo -->
        <section class="card overflow-hidden lg:col-span-3" aria-labelledby="ranking-title">
          <h2 id="ranking-title" class="section-title p-6 pb-3">Ranking completo</h2>
          <div class="overflow-x-auto">
            <table class="w-full min-w-[560px] text-sm">
              <thead class="muted text-left text-xs uppercase">
                <tr class="border-b border-cocoa/10 dark:border-graphite-line">
                  <th class="py-2 pl-6">#</th>
                  <th class="py-2">Livro</th>
                  <th class="py-2 text-center" title="Votos em 1º lugar">1º</th>
                  <th class="py-2 text-center" title="Votos em 2º lugar">2º</th>
                  <th class="py-2 text-center" title="Votos em 3º lugar">3º</th>
                  <th class="py-2 text-right">Pontos</th>
                  <th class="py-2 pr-6 text-right">%</th>
                </tr>
              </thead>
              <tbody>
                @for (e of r.ranking; track e.book.id) {
                  <tr class="border-b border-cocoa/5 last:border-0 dark:border-graphite-line/60" [class]="e.isWinner ? 'bg-amber-soft/40 dark:bg-amber-brand/10' : ''">
                    <td class="py-3 pl-6 font-serif text-lg font-semibold">{{ e.position }}</td>
                    <td class="py-3">
                      <p class="font-semibold">{{ e.book.title }}
                        @if (e.decidedByDraw) { <span class="chip ml-1 bg-paper align-middle dark:bg-graphite" title="Posição definida por sorteio"><app-icon name="shuffle" [size]="11" /> sorteio</span> }
                      </p>
                      <p class="muted text-xs">{{ e.book.author }} · por {{ names(e) }}</p>
                    </td>
                    <td class="py-3 text-center tabular-nums">{{ e.firstPlaceVotes }}</td>
                    <td class="py-3 text-center tabular-nums">{{ e.secondPlaceVotes }}</td>
                    <td class="py-3 text-center tabular-nums">{{ e.thirdPlaceVotes }}</td>
                    <td class="py-3 text-right font-semibold tabular-nums">{{ e.totalPoints }}</td>
                    <td class="py-3 pr-6 text-right tabular-nums">{{ e.pointsPercentage }}%</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      </div>
      <p class="muted mt-6 text-center text-xs">Resultado definitivo: votos e apuração não podem mais ser alterados.</p>
      <div class="mt-4 flex flex-wrap justify-center gap-2">
        <a [routerLink]="['/books', r.winner.book.id]" class="btn-primary"><app-icon name="star" [size]="18" /> Avaliar o livro escolhido</a>
        <a routerLink="/bookshelf" class="btn-secondary"><app-icon name="library" [size]="18" /> Ver a estante do clube</a>
      </div>
    } @else {
      <app-skeleton variant="page" />
    }
  `,
})
export class ResultsPage implements OnInit, OnDestroy {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  readonly id = input.required<string>();
  /** Presente quando o usuário acabou de revelar o resultado. */
  readonly reveal_ = input<string | undefined>(undefined, { alias: 'reveal' });
  readonly results = signal<SelectionResults | null>(null);
  readonly suspense = signal(false);
  readonly revealed = signal(false);
  readonly monthYear = monthYear;
  readonly fmt = formatDate;
  readonly pointsFormat = (v: number) => `${v} pts`;
  private timer: ReturnType<typeof setTimeout> | null = null;

  /** Pódio na ordem visual 2º, 1º, 3º. */
  readonly podium = computed(() => {
    const top = (this.results()?.ranking ?? []).slice(0, 3);
    return [top[1], top[0], top[2]].filter((x): x is RankingEntry => !!x);
  });

  readonly chartData = computed<BarDatum[]>(() =>
    (this.results()?.ranking ?? []).map((e) => ({
      label: e.book.title,
      value: e.totalPoints,
      highlight: e.isWinner,
      detail: `${e.firstPlaceVotes}× 1º, ${e.secondPlaceVotes}× 2º, ${e.thirdPlaceVotes}× 3º · ${e.pointsPercentage}%`,
    })),
  );

  ngOnInit(): void {
    this.api.results(this.id()).subscribe({
      next: (r) => {
        this.results.set(r);
        if (this.reveal_()) {
          this.suspense.set(true);
          this.timer = setTimeout(() => this.reveal(), 2200);
        } else {
          this.reveal(false);
        }
      },
      error: (e) => {
        this.toast.error(e);
        this.router.navigate(['/selections', this.id()]);
      },
    });
  }

  ngOnDestroy(): void {
    if (this.timer) clearTimeout(this.timer);
    confetti.reset();
  }

  reveal(celebrate = true): void {
    if (this.timer) clearTimeout(this.timer);
    this.suspense.set(false);
    this.revealed.set(true);
    if (celebrate || !sessionStorage.getItem(`choppbook.celebrated.${this.id()}`)) {
      sessionStorage.setItem(`choppbook.celebrated.${this.id()}`, '1');
      this.celebrate();
    }
  }

  names = (e: RankingEntry) => e.nominators.map((n) => n.name).join(', ') || '—';

  private celebrate(): void {
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    const colors = ['#D97706', '#F5EBDD', '#422006', '#FBE3BF', '#FFFFFF'];
    confetti({ particleCount: 140, spread: 80, origin: { y: 0.35 }, colors });
    setTimeout(() => confetti({ particleCount: 80, angle: 60, spread: 60, origin: { x: 0, y: 0.6 }, colors }), 300);
    setTimeout(() => confetti({ particleCount: 80, angle: 120, spread: 60, origin: { x: 1, y: 0.6 }, colors }), 500);
  }
}
