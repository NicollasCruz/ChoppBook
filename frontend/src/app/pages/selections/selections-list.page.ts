import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { debounceTime } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { monthYear } from '../../core/format';
import { SelectionSummary } from '../../core/models';
import { RealtimeService } from '../../core/realtime.service';
import { ToastService } from '../../core/ui.services';
import { IconComponent } from '../../shared/icon.component';
import {
  BookCoverComponent,
  EmptyStateComponent,
  PageHeaderComponent,
  ProgressBarComponent,
  SkeletonComponent,
  StatusBadgeComponent,
} from '../../shared/ui.components';

@Component({
  selector: 'app-selections-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink, IconComponent, PageHeaderComponent, StatusBadgeComponent, BookCoverComponent, SkeletonComponent,
    EmptyStateComponent, ProgressBarComponent,
  ],
  template: `
    <app-page-header title="Seleções" subtitle="Todas as rodadas de indicação e votação do clube." eyebrow="Clube">
      @if (canCreate() && !hasActive()) {
        <a routerLink="/selections/new" class="btn-primary"><app-icon name="plus" [size]="18" /> Nova seleção</a>
      }
    </app-page-header>

    @if (selections(); as list) {
      @if (list.length) {
        <div class="grid gap-4 md:grid-cols-2">
          @for (s of list; track s.id) {
            <a [routerLink]="['/selections', s.id]"
               class="card group flex gap-4 p-4 transition hover:-translate-y-0.5 hover:border-amber-brand/40 animate-fade-up">
              @if (s.winnerBook; as w) {
                <app-book-cover class="w-20 shrink-0" [url]="w.coverImageUrl" [title]="w.title" [author]="w.author" [width]="80" />
              } @else {
                <div class="flex w-20 shrink-0 items-center justify-center rounded-md bg-paper text-cocoa/40 dark:bg-graphite dark:text-paper/30"
                     style="aspect-ratio: 2 / 3">
                  <app-icon [name]="s.status === 'Cancelled' ? 'ban' : 'books'" [size]="28" />
                </div>
              }
              <div class="min-w-0 flex-1">
                <div class="flex flex-wrap items-center gap-2">
                  <app-status-badge [status]="s.status" />
                  <span class="muted text-xs">{{ monthYear(s.referenceMonth, s.referenceYear) }}</span>
                </div>
                <h2 class="mt-1.5 truncate text-lg font-semibold group-hover:text-amber-brand">{{ s.title }}</h2>
                @if (s.winnerBook; as w) {
                  <p class="muted truncate text-sm">Vencedor: <span class="font-medium text-cocoa dark:text-paper">{{ w.title }}</span> · {{ w.author }}</p>
                } @else if (s.status !== 'Cancelled') {
                  <div class="mt-3 space-y-2">
                    <app-progress-bar label="Indicações" [value]="s.progress.nominated" [total]="s.progress.participants" />
                    <app-progress-bar label="Votos" [value]="s.progress.voted" [total]="s.progress.participants" />
                  </div>
                } @else {
                  <p class="muted text-sm">Seleção cancelada.</p>
                }
                <p class="muted mt-2 text-xs">Criada por {{ s.createdBy.name }} · {{ s.progress.participants }} participantes</p>
              </div>
            </a>
          }
        </div>
      } @else {
        <app-empty-state icon="vote" title="Nenhuma seleção ainda" message="Crie a primeira seleção para o clube começar a indicar livros.">
          @if (canCreate()) { <a routerLink="/selections/new" class="btn-primary">Criar seleção</a> }
        </app-empty-state>
      }
    } @else {
      <app-skeleton variant="cards" [count]="4" />
    }
  `,
})
export class SelectionsListPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly realtime = inject(RealtimeService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly auth = inject(AuthService);

  readonly selections = signal<SelectionSummary[] | null>(null);
  readonly canCreate = computed(() => !!this.auth.user()?.mayCreateSelections);
  readonly hasActive = computed(() => (this.selections() ?? []).some((s) => s.status !== 'Finished' && s.status !== 'Cancelled'));
  readonly monthYear = monthYear;

  ngOnInit(): void {
    this.load();
    this.realtime.anySelectionChanged$.pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef)).subscribe(() => this.load());
  }

  load(): void {
    this.api.selections().subscribe({ next: (s) => this.selections.set(s), error: (e) => this.toast.error(e) });
  }
}
