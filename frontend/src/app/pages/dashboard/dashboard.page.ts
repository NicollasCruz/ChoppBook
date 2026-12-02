import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { debounceTime } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { greeting, monthYear } from '../../core/format';
import { Dashboard } from '../../core/models';
import { RealtimeService } from '../../core/realtime.service';
import { ToastService } from '../../core/ui.services';
import { IconComponent } from '../../shared/icon.component';
import { SelectionProgressComponent } from '../../shared/selection-progress.component';
import { AvatarComponent, BookCoverComponent, EmptyStateComponent, SkeletonComponent, StatusBadgeComponent } from '../../shared/ui.components';

@Component({
  selector: 'app-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink, IconComponent, BookCoverComponent, AvatarComponent, StatusBadgeComponent, SkeletonComponent,
    EmptyStateComponent, SelectionProgressComponent,
  ],
  template: `
    @if (data(); as d) {
      <header class="mb-8 flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between animate-fade-up">
        <div>
          <p class="text-xs font-semibold uppercase tracking-[0.18em] text-amber-brand">{{ today }}</p>
          <h1 class="text-3xl font-semibold sm:text-4xl">{{ hello }}, {{ firstName(d.userName) }}!</h1>
          <p class="muted mt-1">Que bom ter você por aqui. Veja o que está acontecendo no clube.</p>
        </div>
        @if (d.canCreateSelection) {
          <a routerLink="/selections/new" class="btn-primary"><app-icon name="plus" [size]="18" /> Nova seleção</a>
        }
      </header>

      <div class="grid gap-6 lg:grid-cols-5">
        <!-- Livro do mês -->
        <section class="card relative overflow-hidden p-6 lg:col-span-2 animate-fade-up" aria-labelledby="book-of-month">
          <div class="absolute -top-16 -right-16 h-48 w-48 rounded-full bg-amber-brand/15 blur-2xl"></div>
          <h2 id="book-of-month" class="text-xs font-semibold uppercase tracking-[0.18em] text-amber-brand">
            {{ isCurrentMonth(d) ? 'Livro do mês' : 'Leitura mais recente' }}
          </h2>
          @if (d.currentBook; as cb) {
            <div class="relative mt-4 flex gap-5">
              <app-book-cover class="w-28 shrink-0 sm:w-32" [url]="cb.book.coverImageUrl" [title]="cb.book.title"
                              [author]="cb.book.author" [width]="128" />
              <div class="min-w-0">
                <h3 class="text-2xl font-semibold leading-tight">{{ cb.book.title }}</h3>
                <p class="muted mt-1">{{ cb.book.author }}</p>
                <p class="mt-3 flex flex-wrap gap-2 text-xs">
                  <span class="chip bg-paper dark:bg-graphite">{{ cb.book.pageCount }} páginas</span>
                  <span class="chip bg-paper dark:bg-graphite">{{ monthYear(cb.referenceMonth, cb.referenceYear) }}</span>
                  <span class="chip bg-amber-soft text-amber-deep dark:bg-amber-brand/20 dark:text-amber-soft">{{ cb.totalPoints }} pontos</span>
                </p>
                <p class="muted mt-3 text-sm">Indicado por {{ names(cb.nominators) }}</p>
                <a [routerLink]="['/selections', cb.selectionId, 'results']" class="mt-3 inline-flex items-center gap-1 text-sm font-semibold text-amber-brand hover:underline">
                  Ver votação <app-icon name="arrow-right" [size]="16" />
                </a>
              </div>
            </div>
          } @else {
            <p class="muted mt-4 text-sm">Ainda não há livros escolhidos. A primeira seleção vai definir a estreia do clube!</p>
          }
        </section>

        <!-- Seleção em andamento -->
        <section class="card p-6 lg:col-span-3 animate-fade-up" aria-labelledby="active-selection">
          <h2 id="active-selection" class="text-xs font-semibold uppercase tracking-[0.18em] text-amber-brand">Seleção em andamento</h2>
          @if (d.activeSelection; as s) {
            <div class="mt-3 flex flex-wrap items-center justify-between gap-3">
              <div>
                <h3 class="text-2xl font-semibold">{{ s.title }}</h3>
                <p class="muted text-sm">{{ monthYear(s.referenceMonth, s.referenceYear) }} · criada por {{ s.createdBy.name }}</p>
              </div>
              <app-status-badge [status]="s.status" />
            </div>
            <app-selection-progress class="mt-5" [selection]="s" />
            <div class="mt-5 flex -space-x-2">
              @for (p of s.participants; track p.userId) {
                <app-avatar [name]="p.name" [url]="p.profileImageUrl" [size]="34"
                            [class.opacity-40]="!(s.status === 'AwaitingNominations' || s.status === 'NominationsCompleted' ? p.hasNominated : p.hasVoted)" />
              }
            </div>
            <a [routerLink]="['/selections', s.id]" class="btn-secondary mt-5">Acompanhar seleção <app-icon name="arrow-right" [size]="16" /></a>
          } @else {
            <p class="muted mt-4 text-sm">Nenhuma seleção em andamento no momento.</p>
            @if (d.canCreateSelection) {
              <a routerLink="/selections/new" class="btn-primary mt-4"><app-icon name="plus" [size]="18" /> Criar seleção</a>
            }
          }
        </section>
      </div>

      <!-- Pendências -->
      <section class="mt-8 animate-fade-up" aria-labelledby="pending">
        <h2 id="pending" class="section-title mb-3">Suas pendências</h2>
        @if (d.pendingActions.length) {
          <div class="grid gap-3 sm:grid-cols-2">
            @for (p of d.pendingActions; track p.type) {
              <a [routerLink]="p.route" class="card group flex items-center gap-4 p-4 transition hover:-translate-y-0.5 hover:border-amber-brand/50">
                <span class="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-amber-brand text-white">
                  <app-icon [name]="pendingIcon(p.type)" />
                </span>
                <span class="flex-1 text-sm font-medium">{{ p.message }}</span>
                <app-icon name="arrow-right" class="text-amber-brand transition group-hover:translate-x-1" />
              </a>
            }
          </div>
        } @else {
          <div class="card flex items-center gap-3 p-4 text-sm">
            <app-icon name="check" class="text-emerald-600" /> Tudo em dia! Nenhuma ação pendente.
          </div>
        }
      </section>

      <!-- Últimas leituras -->
      <section class="mt-8 animate-fade-up" aria-labelledby="recent">
        <div class="mb-3 flex items-center justify-between">
          <h2 id="recent" class="section-title">Últimas leituras</h2>
          <a routerLink="/bookshelf" class="text-sm font-semibold text-amber-brand hover:underline">Ver estante</a>
        </div>
        @if (d.recentReads.length) {
          <div class="shelf grid grid-cols-3 gap-4 px-2 sm:grid-cols-4 lg:grid-cols-6">
            @for (r of d.recentReads; track r.selectionId) {
              <a [routerLink]="['/selections', r.selectionId, 'results']" class="group" [title]="r.book.title">
                <app-book-cover [url]="r.book.coverImageUrl" [title]="r.book.title" [author]="r.book.author" [width]="110" [hover]="true" />
                <p class="mt-2 truncate text-sm font-semibold group-hover:text-amber-brand">{{ r.book.title }}</p>
                <p class="muted truncate text-xs">{{ monthYear(r.referenceMonth, r.referenceYear) }}</p>
              </a>
            }
          </div>
        } @else {
          <app-empty-state icon="library" title="Estante vazia" message="Os livros escolhidos pelo clube aparecerão aqui." />
        }
      </section>
    } @else {
      <app-skeleton variant="page" />
    }
  `,
})
export class DashboardPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly realtime = inject(RealtimeService);
  private readonly destroyRef = inject(DestroyRef);

  readonly data = signal<Dashboard | null>(null);
  readonly hello = greeting();
  readonly today = new Intl.DateTimeFormat('pt-BR', { weekday: 'long', day: 'numeric', month: 'long' }).format(new Date());
  readonly monthYear = monthYear;

  ngOnInit(): void {
    this.load();
    this.realtime.anySelectionChanged$
      .pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.load());
  }

  load(): void {
    this.api.dashboard().subscribe({ next: (d) => this.data.set(d), error: (e) => this.toast.error(e) });
  }

  firstName = (name: string) => name.split(' ')[0];
  names = (list: { name: string }[]) => list.map((n) => n.name).join(', ');
  isCurrentMonth(d: Dashboard): boolean {
    const now = new Date();
    return !!d.currentBook && d.currentBook.referenceMonth === now.getMonth() + 1 && d.currentBook.referenceYear === now.getFullYear();
  }
  pendingIcon(type: string): string {
    return { nominate: 'book', vote: 'vote', startVoting: 'play', finish: 'trophy' }[type] ?? 'info';
  }
}
