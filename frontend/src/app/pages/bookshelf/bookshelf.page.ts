import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, effect, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Subject, debounceTime, switchMap } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { monthYear } from '../../core/format';
import { BookRankingEntry, BookshelfEntry } from '../../core/models';
import { ToastService } from '../../core/ui.services';
import { IconComponent } from '../../shared/icon.component';
import { StarsComponent, formatRating } from '../../shared/rating.components';
import { BookCoverComponent, EmptyStateComponent, PageHeaderComponent, SkeletonComponent } from '../../shared/ui.components';

interface Filters {
  year: number | null;
  author: string;
  title: string;
}

@Component({
  selector: 'app-bookshelf-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, IconComponent, PageHeaderComponent, BookCoverComponent, EmptyStateComponent, SkeletonComponent, StarsComponent],
  template: `
    <app-page-header title="Nossa estante" eyebrow="Histórico" subtitle="Todos os livros escolhidos pelo clube, mês a mês." />

    <div class="mb-5 inline-flex rounded-xl bg-cocoa/5 p-1 dark:bg-white/5" role="tablist" aria-label="Modo de exibição">
      @for (t of tabs; track t.id) {
        <button type="button" role="tab" [attr.aria-selected]="tab() === t.id"
                class="flex items-center gap-2 rounded-lg px-4 py-2 text-sm font-semibold transition"
                [class]="tab() === t.id ? 'bg-white text-cocoa shadow-sm dark:bg-graphite-soft dark:text-paper' : 'muted hover:text-cocoa dark:hover:text-paper'"
                (click)="selectTab(t.id)">
          <app-icon [name]="t.icon" [size]="16" /> {{ t.label }}
        </button>
      }
    </div>

    @if (tab() === 'ranking') {
      <p class="muted mb-4 max-w-2xl text-sm">
        Os livros lidos pelo clube, ordenados pela nota geral (média das avaliações dos membros). Em caso de empate, fica à frente quem tem mais avaliações.
      </p>
      @if (ranking(); as list) {
        @if (list.length) {
          <ol class="space-y-3">
            @for (r of list; track r.book.id) {
              <li class="animate-fade-up">
                <a [routerLink]="['/books', r.book.id]" class="card flex items-center gap-4 p-3 transition hover:-translate-y-0.5 hover:shadow-lg sm:p-4">
                  <span class="w-10 shrink-0 text-center font-serif text-2xl font-semibold tabular-nums"
                        [class]="r.position === 1 ? 'text-amber-brand' : r.position ? '' : 'muted'"
                        [attr.aria-label]="r.position ? r.position + 'º lugar' : 'Sem avaliações'">
                    {{ r.position ? r.position + 'º' : '—' }}
                  </span>
                  <app-book-cover class="w-12 shrink-0 sm:w-14" [url]="r.book.coverImageUrl" [title]="r.book.title" [author]="r.book.author" [width]="56" />
                  <div class="min-w-0 flex-1">
                    <h3 class="truncate leading-tight font-semibold">{{ r.book.title }}</h3>
                    <p class="muted truncate text-sm">{{ r.book.author }} · {{ monthYear(r.lastReadMonth, r.lastReadYear) }}</p>
                    <p class="mt-1 text-xs" [class]="r.myRating ? 'muted' : 'font-semibold text-amber-brand'">
                      {{ r.myRating ? 'Sua nota: ' + r.myRating + (r.myRating === 1 ? ' estrela' : ' estrelas') : 'Você ainda não avaliou' }}
                    </p>
                  </div>
                  <div class="shrink-0 text-right">
                    <p class="font-serif text-2xl font-semibold tabular-nums sm:text-3xl" [class]="r.averageRating == null ? 'muted' : ''">{{ rating(r.averageRating) }}</p>
                    <app-stars [value]="r.averageRating" [size]="14" />
                    <p class="muted text-xs">{{ r.reviewCount === 1 ? '1 avaliação' : r.reviewCount + ' avaliações' }}</p>
                  </div>
                </a>
              </li>
            }
          </ol>
        } @else {
          <app-empty-state icon="trophy" title="Ranking vazio" message="Quando a primeira seleção for finalizada, avalie o livro para ele entrar no ranking." />
        }
      } @else {
        <app-skeleton variant="list" [count]="4" />
      }
    } @else {
    <div class="card mb-6 grid gap-3 p-4 sm:grid-cols-[10rem_1fr_1fr]" role="search">
      <select class="input" [ngModel]="filters().year" (ngModelChange)="update({ year: $event })" aria-label="Filtrar por ano">
        <option [ngValue]="null">Todos os anos</option>
        @for (y of years(); track y) { <option [ngValue]="y">{{ y }}</option> }
      </select>
      <input class="input" placeholder="Filtrar por título" [ngModel]="filters().title" (ngModelChange)="update({ title: $event })" aria-label="Filtrar por título" />
      <input class="input" placeholder="Filtrar por autor" [ngModel]="filters().author" (ngModelChange)="update({ author: $event })" aria-label="Filtrar por autor" />
    </div>

    @if (entries(); as list) {
      @if (list.length) {
        @for (shelf of shelves(); track shelf.year) {
          <section class="mb-10" [attr.aria-label]="'Leituras de ' + shelf.year">
            <h2 class="section-title mb-4">{{ shelf.year }}</h2>
            <div class="shelf grid grid-cols-1 gap-5 px-1 sm:grid-cols-2 xl:grid-cols-3">
              @for (e of shelf.items; track e.selectionId) {
                <article class="card flex gap-4 p-4 animate-fade-up">
                  <a [routerLink]="['/books', e.book.id]" class="w-24 shrink-0" [attr.aria-label]="'Ver ' + e.book.title">
                    <app-book-cover [url]="e.book.coverImageUrl" [title]="e.book.title" [author]="e.book.author" [width]="96" [hover]="true" />
                  </a>
                  <div class="flex min-w-0 flex-1 flex-col">
                    <p class="text-xs font-semibold tracking-wide text-amber-brand uppercase">{{ monthYear(e.referenceMonth, e.referenceYear) }}</p>
                    <h3 class="mt-0.5 leading-tight font-semibold"><a [routerLink]="['/books', e.book.id]" class="hover:text-amber-brand">{{ e.book.title }}</a></h3>
                    <p class="muted text-sm">{{ e.book.author }}</p>
                    <p class="mt-2 flex flex-wrap gap-1.5 text-xs">
                      <span class="chip bg-paper dark:bg-graphite">{{ e.book.pageCount }} páginas</span>
                      <span class="chip bg-amber-soft text-amber-deep dark:bg-amber-brand/20 dark:text-amber-soft">{{ e.totalPoints }} pontos</span>
                    </p>
                    <p class="mt-2 flex items-center gap-1.5 text-sm">
                      <app-stars [value]="e.averageRating" [size]="15" />
                      @if (e.averageRating != null) {
                        <span class="font-semibold tabular-nums">{{ rating(e.averageRating) }}</span>
                        <span class="muted text-xs">({{ e.reviewCount }})</span>
                      } @else {
                        <span class="muted text-xs">sem avaliações</span>
                      }
                    </p>
                    <p class="muted mt-1 text-xs">Indicado por {{ names(e) }}</p>
                    <div class="mt-auto flex flex-wrap gap-x-4 pt-2 text-sm font-semibold text-amber-brand">
                      <a [routerLink]="['/books', e.book.id]" class="inline-flex items-center gap-1 hover:underline">
                        <app-icon name="star" [size]="15" /> Avaliar
                      </a>
                      <a [routerLink]="['/selections', e.selectionId, 'results']" class="inline-flex items-center gap-1 hover:underline">
                        Resultado <app-icon name="arrow-right" [size]="15" />
                      </a>
                    </div>
                  </div>
                </article>
              }
            </div>
          </section>
        }
      } @else {
        <app-empty-state icon="library" title="Nenhum livro encontrado"
                         [message]="hasFilters() ? 'Tente ajustar os filtros.' : 'Quando a primeira seleção for finalizada, o livro vencedor aparecerá aqui.'" />
      }
    } @else {
      <app-skeleton variant="cards" [count]="6" />
    }
    }
  `,
})
export class BookshelfPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly router = inject(Router);

  /** Aba ativa, vinda da query string (?view=ranking). */
  readonly view = input<string | undefined>();
  readonly tab = computed(() => (this.view() === 'ranking' ? 'ranking' : 'shelf'));
  readonly tabs = [
    { id: 'shelf', label: 'Estante', icon: 'library' },
    { id: 'ranking', label: 'Ranking', icon: 'trophy' },
  ] as const;
  readonly ranking = signal<BookRankingEntry[] | null>(null);
  readonly rating = formatRating;

  constructor() {
    // Carrega o ranking na primeira vez que a aba é aberta.
    effect(() => {
      if (this.tab() === 'ranking' && this.ranking() === null) {
        this.api.bookRanking().subscribe({ next: (r) => this.ranking.set(r), error: (e) => this.toast.error(e) });
      }
    });
  }

  selectTab(id: 'shelf' | 'ranking'): void {
    void this.router.navigate([], { queryParams: { view: id === 'ranking' ? 'ranking' : null }, replaceUrl: true });
  }

  readonly filters = signal<Filters>({ year: null, author: '', title: '' });
  readonly entries = signal<BookshelfEntry[] | null>(null);
  readonly years = signal<number[]>([]);
  readonly monthYear = monthYear;
  private readonly filters$ = new Subject<Filters>();

  readonly hasFilters = computed(() => {
    const f = this.filters();
    return !!(f.year || f.author.trim() || f.title.trim());
  });

  readonly shelves = computed(() => {
    const groups = new Map<number, BookshelfEntry[]>();
    for (const e of this.entries() ?? []) groups.set(e.referenceYear, [...(groups.get(e.referenceYear) ?? []), e]);
    return [...groups.entries()].sort((a, b) => b[0] - a[0]).map(([year, items]) => ({ year, items }));
  });

  ngOnInit(): void {
    this.filters$
      .pipe(
        debounceTime(300),
        switchMap((f) => this.api.bookshelf({ year: f.year, author: f.author.trim(), title: f.title.trim() })),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({ next: (e) => this.entries.set(e), error: (e) => this.toast.error(e) });

    // Carga inicial (também define os anos disponíveis para o filtro).
    this.api.bookshelf({}).subscribe({
      next: (e) => {
        this.entries.set(e);
        this.years.set([...new Set(e.map((x) => x.referenceYear))].sort((a, b) => b - a));
      },
      error: (e) => this.toast.error(e),
    });
  }

  update(patch: Partial<Filters>): void {
    this.filters.update((f) => ({ ...f, ...patch }));
    this.filters$.next(this.filters());
  }

  names = (e: BookshelfEntry) => e.nominators.map((n) => n.name).join(', ');
}
