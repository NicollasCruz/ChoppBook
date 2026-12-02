import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Subject, catchError, debounceTime, distinctUntilChanged, forkJoin, of, switchMap, tap } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { formatDateTime } from '../../core/format';
import { BookSearchResult, MyNominations, NominationItemRequest, SelectionDetail } from '../../core/models';
import { ToastService } from '../../core/ui.services';
import { IconComponent } from '../../shared/icon.component';
import { BookCoverComponent, PageHeaderComponent, SkeletonComponent } from '../../shared/ui.components';

interface Slot {
  bookId: string | null;
  title: string;
  author: string;
  pageCount: number | null;
  isbn: string;
  coverImageUrl: string;
  synopsis: string;
  justification: string;
  /** Edição manual dos dados do livro (cadastro sem catálogo). */
  manual: boolean;
}

const emptySlot = (): Slot => ({
  bookId: null, title: '', author: '', pageCount: null, isbn: '', coverImageUrl: '', synopsis: '', justification: '', manual: false,
});

const normalize = (v: string) => v.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim();

@Component({
  selector: 'app-nominate-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, IconComponent, PageHeaderComponent, BookCoverComponent, SkeletonComponent],
  template: `
    @if (selection() && mine(); as m) {
      <app-page-header title="Minhas indicações" [eyebrow]="selection()!.title" [backLink]="'/selections/' + id()"
                       backLabel="Voltar para a seleção"
                       [subtitle]="'Indique exatamente 3 livros diferentes, com ' + m.minPages + ' a ' + m.maxPages + ' páginas.'" />

      @if (!m.canEdit) {
        <div class="card mb-6 flex items-center gap-3 p-4 text-sm">
          <app-icon name="lock" class="text-amber-brand" /> A fase de indicações está encerrada. Suas indicações não podem mais ser alteradas.
        </div>
      } @else if (m.submittedAt) {
        <div class="card mb-6 flex items-center gap-3 p-4 text-sm">
          <app-icon name="check" class="text-emerald-600" /> Indicações enviadas em {{ fmt(m.submittedAt) }}. Você pode editá-las enquanto a fase estiver aberta.
        </div>
      }

      <div class="grid gap-5 lg:grid-cols-3">
        @for (slot of slots(); track $index; let i = $index) {
          <section class="card flex flex-col p-5 animate-fade-up" [class.ring-2]="active() === i" [class.ring-amber-brand]="active() === i"
                   [attr.aria-label]="'Indicação ' + (i + 1)">
            <div class="mb-4 flex items-center justify-between">
              <span class="flex h-8 w-8 items-center justify-center rounded-full bg-amber-brand font-bold text-white">{{ i + 1 }}</span>
              @if (m.canEdit && (slot.title || slot.manual)) {
                <button type="button" class="btn-ghost !px-2 !py-1 text-xs" (click)="clearSlot(i)"><app-icon name="trash" [size]="14" /> Limpar</button>
              }
            </div>

            @if (slot.title && !slot.manual) {
              <div class="flex gap-3">
                <app-book-cover class="w-20 shrink-0" [url]="slot.coverImageUrl" [title]="slot.title" [author]="slot.author" [width]="80" />
                <div class="min-w-0">
                  <h3 class="font-semibold leading-tight">{{ slot.title }}</h3>
                  <p class="muted text-sm">{{ slot.author }}</p>
                  <p class="mt-1 text-sm" [class]="pagesOk(slot) ? '' : 'text-red-700 dark:text-red-400'">
                    {{ slot.pageCount ?? '?' }} páginas
                  </p>
                  @if (m.canEdit && !slot.bookId) {
                    <button type="button" class="mt-1 text-xs font-semibold text-amber-brand hover:underline" (click)="slot.manual = true; refresh()">Editar dados</button>
                  }
                </div>
              </div>
              @if (!pagesOk(slot)) {
                <p class="field-error">Fora do limite de {{ m.minPages }} a {{ m.maxPages }} páginas{{ slot.pageCount ? '' : ' (informe a quantidade)' }}.</p>
              }
            } @else if (slot.manual) {
              <div class="space-y-3">
                <input class="input" placeholder="Título *" [(ngModel)]="slot.title" (ngModelChange)="refresh()" maxlength="300" [attr.aria-label]="'Título do livro ' + (i + 1)" />
                <input class="input" placeholder="Autor *" [(ngModel)]="slot.author" (ngModelChange)="refresh()" maxlength="200" [attr.aria-label]="'Autor do livro ' + (i + 1)" />
                <div class="grid grid-cols-2 gap-2">
                  <input class="input" type="number" placeholder="Páginas *" [(ngModel)]="slot.pageCount" (ngModelChange)="refresh()" min="1" [attr.aria-label]="'Páginas do livro ' + (i + 1)" />
                  <input class="input" placeholder="ISBN" [(ngModel)]="slot.isbn" maxlength="20" [attr.aria-label]="'ISBN do livro ' + (i + 1)" />
                </div>
                <input class="input" placeholder="URL da capa (https://...)" [(ngModel)]="slot.coverImageUrl" (ngModelChange)="refresh()" [attr.aria-label]="'URL da capa do livro ' + (i + 1)" />
                <textarea class="input" rows="2" placeholder="Sinopse" [(ngModel)]="slot.synopsis" maxlength="4000" [attr.aria-label]="'Sinopse do livro ' + (i + 1)"></textarea>
                @if (slot.pageCount && !pagesOk(slot)) {
                  <p class="field-error">Fora do limite de {{ m.minPages }} a {{ m.maxPages }} páginas.</p>
                }
                <button type="button" class="text-xs font-semibold text-amber-brand hover:underline" (click)="slot.manual = false; refresh()">Concluir</button>
              </div>
            } @else if (m.canEdit) {
              <div class="flex flex-1 flex-col items-center justify-center gap-3 rounded-xl border-2 border-dashed border-cocoa/15 p-6 text-center dark:border-graphite-line">
                <app-icon name="books" [size]="32" class="text-cocoa/30 dark:text-paper/30" />
                <button type="button" class="btn-secondary w-full" (click)="activate(i)"><app-icon name="search" [size]="16" /> Buscar livro</button>
                <button type="button" class="text-xs font-semibold text-amber-brand hover:underline" (click)="slot.manual = true; refresh()">Cadastrar manualmente</button>
              </div>
            }

            @if (slot.title || slot.manual) {
              <label class="label mt-4" [for]="'just-' + i">Por que este livro? <span class="muted font-normal">(opcional)</span></label>
              <textarea [id]="'just-' + i" class="input" rows="2" [(ngModel)]="slot.justification" [disabled]="!m.canEdit" maxlength="1000"
                        placeholder="Convença o clube!"></textarea>
            }
          </section>
        }
      </div>

      <!-- Busca -->
      @if (active() !== null && m.canEdit) {
        <section class="card mt-6 p-5 animate-fade-up" aria-label="Buscar livro">
          <div class="flex items-center justify-between gap-3">
            <h2 class="section-title">Buscar livro para a indicação {{ active()! + 1 }}</h2>
            <button type="button" class="btn-ghost !p-2" (click)="active.set(null)" aria-label="Fechar busca"><app-icon name="x" /></button>
          </div>
          <div class="relative mt-3">
            <app-icon name="search" class="pointer-events-none absolute top-1/2 left-3.5 -translate-y-1/2 text-cocoa/40 dark:text-paper/40" [size]="18" />
            <input class="input !pl-10" placeholder="Título, autor ou ISBN" [ngModel]="query()" (ngModelChange)="search($event)" autofocus
                   aria-label="Buscar por título, autor ou ISBN" />
          </div>
          <p class="muted mt-2 text-xs">Resultados do catálogo do clube, Google Books e Open Library.</p>

          @if (searching()) {
            <app-skeleton class="mt-4" [count]="3" />
          } @else if (results().length) {
            <ul class="mt-4 grid gap-2 sm:grid-cols-2">
              @for (r of results(); track $index) {
                <li>
                  <button type="button" (click)="pick(r)"
                          class="flex w-full gap-3 rounded-xl border border-transparent p-2 text-left transition hover:border-amber-brand/40 hover:bg-paper dark:hover:bg-graphite">
                    <app-book-cover class="w-12 shrink-0" [url]="r.coverImageUrl" [title]="r.title" [author]="r.author" [width]="48" />
                    <span class="min-w-0 flex-1">
                      <span class="line-clamp-2 block text-sm font-semibold">{{ r.title }}</span>
                      <span class="muted block truncate text-xs">{{ r.author }}</span>
                      <span class="mt-1 flex flex-wrap gap-1 text-[11px]">
                        <span class="chip bg-paper dark:bg-graphite" [class]="r.pageCount && !inRange(r.pageCount) ? 'text-red-700' : ''">
                          {{ r.pageCount ? r.pageCount + ' p.' : 'páginas ?' }}
                        </span>
                        <span class="chip bg-paper dark:bg-graphite">{{ sourceLabel(r.source) }}</span>
                      </span>
                    </span>
                  </button>
                </li>
              }
            </ul>
          } @else if (query().length >= 2) {
            <p class="muted mt-4 text-sm">Nenhum livro encontrado. Que tal <button type="button" class="font-semibold text-amber-brand hover:underline" (click)="manualFromQuery()">cadastrar manualmente</button>?</p>
          }
        </section>
      }

      @if (m.canEdit) {
        <div class="sticky bottom-20 z-20 mt-6 flex flex-col items-stretch gap-3 rounded-2xl bg-cocoa p-4 text-paper shadow-xl sm:flex-row sm:items-center lg:bottom-4 dark:bg-graphite-soft">
          <p class="flex-1 text-sm">
            @if (problems().length) { <app-icon name="info" [size]="16" class="mr-1 align-[-3px]" /> {{ problems()[0] }} }
            @else { <app-icon name="check" [size]="16" class="mr-1 align-[-3px]" /> Tudo certo! Envie suas indicações. }
          </p>
          <button type="button" class="btn-primary" [disabled]="saving() || problems().length > 0" (click)="submit()">
            {{ saving() ? 'Enviando...' : m.submittedAt ? 'Salvar alterações' : 'Enviar indicações' }}
          </button>
        </div>
      }
    } @else {
      <app-skeleton variant="page" />
    }
  `,
})
export class NominatePage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly id = input.required<string>();
  readonly selection = signal<SelectionDetail | null>(null);
  readonly mine = signal<MyNominations | null>(null);
  readonly slots = signal<Slot[]>([emptySlot(), emptySlot(), emptySlot()]);
  readonly active = signal<number | null>(null);
  readonly query = signal('');
  readonly results = signal<BookSearchResult[]>([]);
  readonly searching = signal(false);
  readonly saving = signal(false);
  readonly fmt = formatDateTime;
  private readonly search$ = new Subject<string>();

  /** Mensagens de validação (mesmas regras aplicadas pela API). */
  readonly problems = computed(() => {
    const list: string[] = [];
    const slots = this.slots();
    const filled = slots.filter((s) => s.title.trim());
    if (filled.length < 3) list.push(`Escolha mais ${3 - filled.length} livro(s).`);
    for (const s of filled) {
      if (!s.author.trim()) list.push(`Informe o autor de "${s.title}".`);
      else if (!this.pagesOk(s)) list.push(`"${s.title}" está fora do limite de páginas.`);
    }
    const keys = filled.map((s) => s.bookId ?? `${normalize(s.title)}|${normalize(s.author)}`);
    if (new Set(keys).size !== keys.length) list.push('Os três livros devem ser diferentes.');
    return list;
  });

  ngOnInit(): void {
    forkJoin([this.api.selection(this.id()), this.api.myNominations(this.id())]).subscribe({
      next: ([s, m]) => {
        if (!s.viewer.isParticipant) {
          this.toast.error('Você não é participante desta seleção.');
          this.router.navigate(['/selections', this.id()]);
          return;
        }
        this.selection.set(s);
        this.mine.set(m);
        if (m.items.length) {
          this.slots.set(
            m.items.map((n) => ({
              bookId: n.book.id, title: n.book.title, author: n.book.author, pageCount: n.book.pageCount,
              isbn: n.book.isbn ?? '', coverImageUrl: n.book.coverImageUrl ?? '', synopsis: n.book.synopsis ?? '',
              justification: n.justification ?? '', manual: false,
            })),
          );
        }
      },
      error: (e) => {
        this.toast.error(e);
        this.router.navigate(['/selections', this.id()]);
      },
    });

    this.search$
      .pipe(
        debounceTime(400),
        distinctUntilChanged(),
        tap((q) => this.searching.set(q.trim().length >= 2)),
        switchMap((q) => (q.trim().length >= 2 ? this.api.searchBooks(q.trim()).pipe(catchError(() => of([]))) : of([]))),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((r) => {
        this.results.set(r);
        this.searching.set(false);
      });
  }

  inRange(pages: number): boolean {
    const m = this.mine();
    return !!m && pages >= m.minPages && pages <= m.maxPages;
  }

  pagesOk(slot: Slot): boolean {
    return !!slot.pageCount && this.inRange(Number(slot.pageCount));
  }

  /** Força a reavaliação das validações após edições nos campos. */
  refresh(): void {
    this.slots.update((s) => [...s]);
  }

  activate(i: number): void {
    this.active.set(i);
    this.query.set('');
    this.results.set([]);
  }

  search(q: string): void {
    this.query.set(q);
    this.search$.next(q);
  }

  sourceLabel(source: string): string {
    return { catalog: 'Catálogo do clube', google: 'Google Books', openlibrary: 'Open Library' }[source] ?? source;
  }

  pick(r: BookSearchResult): void {
    const i = this.active();
    if (i === null) return;
    this.slots.update((list) =>
      list.map((s, idx) =>
        idx !== i
          ? s
          : {
              ...s,
              bookId: r.bookId,
              title: r.title,
              author: r.author,
              pageCount: r.pageCount,
              isbn: r.isbn ?? '',
              coverImageUrl: r.coverImageUrl ?? '',
              synopsis: r.synopsis ?? '',
              // Livro externo sem número de páginas: abre a edição manual para completar.
              manual: !r.bookId && !r.pageCount,
            },
      ),
    );
    this.active.set(null);
  }

  manualFromQuery(): void {
    const i = this.active();
    if (i === null) return;
    this.slots.update((list) => list.map((s, idx) => (idx === i ? { ...emptySlot(), title: this.query(), manual: true } : s)));
    this.active.set(null);
  }

  clearSlot(i: number): void {
    this.slots.update((list) => list.map((s, idx) => (idx === i ? emptySlot() : s)));
  }

  submit(): void {
    if (this.problems().length) return;
    const items: NominationItemRequest[] = this.slots().map((s) => ({
      bookId: s.bookId,
      title: s.bookId ? null : s.title.trim(),
      author: s.bookId ? null : s.author.trim(),
      pageCount: s.bookId ? null : Number(s.pageCount),
      isbn: s.bookId ? null : s.isbn.trim() || null,
      coverImageUrl: s.bookId ? null : s.coverImageUrl.trim() || null,
      synopsis: s.bookId ? null : s.synopsis.trim() || null,
      justification: s.justification.trim() || null,
    }));

    this.saving.set(true);
    this.api.submitNominations(this.id(), items).subscribe({
      next: () => {
        this.toast.success('Indicações enviadas! Agora é aguardar os demais participantes.');
        this.router.navigate(['/selections', this.id()]);
      },
      error: (e) => {
        this.toast.error(e);
        this.saving.set(false);
      },
    });
  }
}
