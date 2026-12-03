import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { formatDate, monthYear } from '../../core/format';
import { BookReview, BookReviews } from '../../core/models';
import { ConfirmService, ToastService } from '../../core/ui.services';
import { IconComponent } from '../../shared/icon.component';
import { StarInputComponent, StarsComponent, formatRating } from '../../shared/rating.components';
import { AvatarComponent, BookCoverComponent, PageHeaderComponent, SkeletonComponent } from '../../shared/ui.components';

/** Página do livro: dados, nota geral, posição no ranking, avaliação do usuário e avaliações do clube. */
@Component({
  selector: 'app-book-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, IconComponent, PageHeaderComponent, BookCoverComponent, AvatarComponent, SkeletonComponent,
    StarsComponent, StarInputComponent],
  template: `
    @if (data(); as d) {
      <app-page-header [title]="d.book.title" [eyebrow]="d.book.author" backLink="/bookshelf" backLabel="Nossa estante" />

      <div class="grid gap-6 lg:grid-cols-[17rem_1fr]">
        <!-- Livro -->
        <aside class="space-y-4">
          <app-book-cover class="mx-auto w-48 lg:w-full" [url]="d.book.coverImageUrl" [title]="d.book.title" [author]="d.book.author" [width]="272" />
          <div class="card p-4 text-sm">
            <p><span class="muted">Páginas:</span> {{ d.book.pageCount }}</p>
            @if (d.book.isbn) { <p class="mt-1"><span class="muted">ISBN:</span> {{ d.book.isbn }}</p> }
            @if (d.readings.length) {
              <p class="muted mt-3 text-xs font-semibold uppercase">Lido pelo clube em</p>
              <ul class="mt-1 space-y-1">
                @for (r of d.readings; track r.selectionId) {
                  <li>
                    <a [routerLink]="['/selections', r.selectionId, 'results']" class="inline-flex items-center gap-1 font-medium text-amber-brand hover:underline">
                      {{ monthYear(r.referenceMonth, r.referenceYear) }} <app-icon name="arrow-right" [size]="14" />
                    </a>
                  </li>
                }
              </ul>
            }
          </div>
        </aside>

        <div class="min-w-0 space-y-6">
          <!-- Nota geral -->
          <section class="card grid gap-6 p-6 sm:grid-cols-[auto_1fr]" aria-labelledby="overall">
            <div class="text-center sm:pr-6 sm:border-r sm:border-cocoa/10 dark:sm:border-graphite-line">
              <h2 id="overall" class="muted text-xs font-semibold tracking-wide uppercase">Nota geral</h2>
              <p class="mt-1 font-serif text-6xl font-semibold tabular-nums" [class]="d.summary.average == null ? 'muted' : 'text-amber-brand'">
                {{ rating(d.summary.average) }}
              </p>
              <app-stars [value]="d.summary.average" [size]="20" />
              <p class="muted mt-1 text-sm">{{ countLabel(d.summary.count) }}</p>
              @if (d.rankingPosition) {
                <a routerLink="/bookshelf" [queryParams]="{ view: 'ranking' }"
                   class="chip mt-3 inline-flex bg-amber-soft text-amber-deep hover:underline dark:bg-amber-brand/20 dark:text-amber-soft">
                  <app-icon name="trophy" [size]="13" /> {{ d.rankingPosition }}º de {{ d.rankedBooks }} no ranking
                </a>
              }
            </div>
            <ul class="space-y-1.5 self-center" aria-label="Distribuição das notas">
              @for (row of distribution(); track row.stars) {
                <li class="flex items-center gap-3 text-sm">
                  <span class="flex w-10 shrink-0 items-center gap-1 tabular-nums">{{ row.stars }} <app-icon name="star" [size]="13" class="text-amber-brand" /></span>
                  <span class="h-2.5 flex-1 overflow-hidden rounded-full bg-cocoa/10 dark:bg-white/10">
                    <span class="block h-full rounded-full bg-amber-brand transition-all" [style.width.%]="row.percent"></span>
                  </span>
                  <span class="muted w-8 text-right tabular-nums">{{ row.count }}</span>
                </li>
              }
            </ul>
          </section>

          <!-- Minha avaliação -->
          @if (d.canReview) {
            <section class="card p-6" aria-labelledby="mine">
              <h2 id="mine" class="section-title">{{ d.myReview ? 'Sua avaliação' : 'Avalie este livro' }}</h2>
              <p class="muted mt-1 text-sm">Sua nota entra na nota geral do livro e no ranking das leituras do clube.</p>
              <form class="mt-4 space-y-4" (ngSubmit)="save()">
                <app-star-input [(value)]="myRating" />
                <label class="block">
                  <span class="mb-1 block text-sm font-medium">Comentário <span class="muted font-normal">(opcional)</span></span>
                  <textarea class="input min-h-24" name="comment" maxlength="2000" [(ngModel)]="myComment"
                            placeholder="O que você achou da leitura?"></textarea>
                  <span class="muted mt-1 block text-right text-xs tabular-nums">{{ myComment().length }}/2000</span>
                </label>
                <div class="flex flex-wrap gap-2">
                  <button type="submit" class="btn-primary" [disabled]="!myRating() || saving()">
                    <app-icon name="check" [size]="18" /> {{ d.myReview ? 'Atualizar avaliação' : 'Enviar avaliação' }}
                  </button>
                  @if (d.myReview) {
                    <button type="button" class="btn-ghost" [disabled]="saving()" (click)="removeMine()">
                      <app-icon name="trash" [size]="17" /> Remover
                    </button>
                  }
                </div>
              </form>
            </section>
          } @else {
            <div class="card flex items-start gap-3 p-5 text-sm">
              <app-icon name="info" class="mt-0.5 text-amber-brand" />
              <p>Este livro ainda não foi lido pelo clube. As avaliações abrem quando ele vencer uma seleção.</p>
            </div>
          }

          <!-- Avaliações do clube -->
          <section aria-labelledby="reviews">
            <h2 id="reviews" class="section-title mb-3">Avaliações do clube</h2>
            @if (d.reviews.length) {
              <ul class="space-y-3">
                @for (r of d.reviews; track r.id) {
                  <li class="card p-4 animate-fade-up">
                    <div class="flex items-start gap-3">
                      <app-avatar [name]="r.user.name" [url]="r.user.profileImageUrl" [size]="38" />
                      <div class="min-w-0 flex-1">
                        <div class="flex flex-wrap items-center gap-x-3 gap-y-1">
                          <span class="font-semibold">{{ r.user.name }}</span>
                          <app-stars [value]="r.rating" [size]="15" />
                          <span class="muted text-xs">{{ date(r.updatedAt) }}</span>
                        </div>
                        @if (r.comment) { <p class="mt-1.5 text-sm whitespace-pre-line [overflow-wrap:anywhere]">{{ r.comment }}</p> }
                      </div>
                      @if (r.canDelete && r.id !== d.myReview?.id) {
                        <button type="button" class="btn-ghost !p-2" (click)="remove(r)" [attr.aria-label]="'Remover avaliação de ' + r.user.name">
                          <app-icon name="trash" [size]="16" />
                        </button>
                      }
                    </div>
                  </li>
                }
              </ul>
            } @else {
              <p class="muted card p-5 text-sm">Ninguém avaliou este livro ainda.</p>
            }
          </section>
        </div>
      </div>
    } @else {
      <app-skeleton variant="page" />
    }
  `,
})
export class BookPage implements OnInit {
  readonly id = input.required<string>();
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly confirm = inject(ConfirmService);

  readonly data = signal<BookReviews | null>(null);
  readonly myRating = signal(0);
  readonly myComment = signal('');
  readonly saving = signal(false);
  readonly monthYear = monthYear;
  readonly rating = formatRating;
  readonly date = formatDate;

  readonly distribution = computed(() => {
    const s = this.data()?.summary;
    if (!s) return [];
    return [5, 4, 3, 2, 1].map((stars) => {
      const count = s.distribution[stars - 1] ?? 0;
      return { stars, count, percent: s.count ? (count / s.count) * 100 : 0 };
    });
  });

  ngOnInit(): void {
    this.load();
  }

  countLabel(count: number): string {
    return count === 0 ? 'Sem avaliações' : count === 1 ? '1 avaliação' : `${count} avaliações`;
  }

  save(): void {
    if (!this.myRating() || this.saving()) return;
    this.saving.set(true);
    const comment = this.myComment().trim() || null;
    this.api.submitReview(this.id(), { rating: this.myRating(), comment }).subscribe({
      next: () => {
        this.toast.success('Avaliação salva. Obrigado!');
        this.load();
      },
      error: (e) => {
        this.saving.set(false);
        this.toast.error(e);
      },
    });
  }

  async removeMine(): Promise<void> {
    const ok = await this.confirm.ask({ title: 'Remover sua avaliação?', message: 'Sua nota deixará de contar na nota geral do livro.', confirmText: 'Remover', danger: true });
    if (!ok) return;
    this.saving.set(true);
    this.api.deleteMyReview(this.id()).subscribe({
      next: () => {
        this.toast.success('Avaliação removida.');
        this.load();
      },
      error: (e) => {
        this.saving.set(false);
        this.toast.error(e);
      },
    });
  }

  async remove(review: BookReview): Promise<void> {
    const ok = await this.confirm.ask({
      title: 'Remover avaliação?',
      message: `A avaliação de ${review.user.name} será removida e deixará de contar na nota geral.`,
      confirmText: 'Remover',
      danger: true,
    });
    if (!ok) return;
    this.api.deleteReview(this.id(), review.id).subscribe({
      next: () => {
        this.toast.success('Avaliação removida.');
        this.load();
      },
      error: (e) => this.toast.error(e),
    });
  }

  private load(): void {
    this.api.bookReviews(this.id()).subscribe({
      next: (d) => {
        this.data.set(d);
        this.myRating.set(d.myReview?.rating ?? 0);
        this.myComment.set(d.myReview?.comment ?? '');
        this.saving.set(false);
      },
      error: (e) => this.toast.error(e, 'Não foi possível carregar o livro.'),
    });
  }
}
