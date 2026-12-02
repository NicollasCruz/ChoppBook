import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Subject, debounceTime, switchMap } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { monthYear } from '../../core/format';
import { BookshelfEntry } from '../../core/models';
import { ToastService } from '../../core/ui.services';
import { IconComponent } from '../../shared/icon.component';
import { BookCoverComponent, EmptyStateComponent, PageHeaderComponent, SkeletonComponent } from '../../shared/ui.components';

interface Filters {
  year: number | null;
  author: string;
  title: string;
}

@Component({
  selector: 'app-bookshelf-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, IconComponent, PageHeaderComponent, BookCoverComponent, EmptyStateComponent, SkeletonComponent],
  template: `
    <app-page-header title="Nossa estante" eyebrow="Histórico" subtitle="Todos os livros escolhidos pelo clube, mês a mês." />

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
                  <app-book-cover class="w-24 shrink-0" [url]="e.book.coverImageUrl" [title]="e.book.title" [author]="e.book.author" [width]="96" [hover]="true" />
                  <div class="flex min-w-0 flex-1 flex-col">
                    <p class="text-xs font-semibold tracking-wide text-amber-brand uppercase">{{ monthYear(e.referenceMonth, e.referenceYear) }}</p>
                    <h3 class="mt-0.5 leading-tight font-semibold">{{ e.book.title }}</h3>
                    <p class="muted text-sm">{{ e.book.author }}</p>
                    <p class="mt-2 flex flex-wrap gap-1.5 text-xs">
                      <span class="chip bg-paper dark:bg-graphite">{{ e.book.pageCount }} páginas</span>
                      <span class="chip bg-amber-soft text-amber-deep dark:bg-amber-brand/20 dark:text-amber-soft">{{ e.totalPoints }} pontos</span>
                    </p>
                    <p class="muted mt-2 text-xs">Indicado por {{ names(e) }}</p>
                    <a [routerLink]="['/selections', e.selectionId, 'results']" class="mt-auto inline-flex items-center gap-1 pt-2 text-sm font-semibold text-amber-brand hover:underline">
                      Resultado completo <app-icon name="arrow-right" [size]="15" />
                    </a>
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
  `,
})
export class BookshelfPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly destroyRef = inject(DestroyRef);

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
