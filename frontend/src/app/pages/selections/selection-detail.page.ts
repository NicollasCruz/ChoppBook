import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { Observable, debounceTime } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { formatDateTime, monthYear } from '../../core/format';
import { NominationOption, SelectionAction, SelectionDetail } from '../../core/models';
import { RealtimeService } from '../../core/realtime.service';
import { ConfirmService, ToastService } from '../../core/ui.services';
import { IconComponent } from '../../shared/icon.component';
import { SelectionProgressComponent } from '../../shared/selection-progress.component';
import {
  AvatarComponent,
  BookCoverComponent,
  PageHeaderComponent,
  SkeletonComponent,
  StatusBadgeComponent,
} from '../../shared/ui.components';

@Component({
  selector: 'app-selection-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink, IconComponent, PageHeaderComponent, StatusBadgeComponent, AvatarComponent, BookCoverComponent,
    SkeletonComponent, SelectionProgressComponent,
  ],
  template: `
    @if (selection(); as s) {
      <app-page-header [title]="s.title" [eyebrow]="monthYear(s.referenceMonth, s.referenceYear)" backLink="/selections" backLabel="Seleções"
                       [subtitle]="'Criada por ' + s.createdBy.name + ' · livros de ' + s.minPages + ' a ' + s.maxPages + ' páginas'">
        <app-status-badge [status]="s.status" />
      </app-page-header>

      <div class="grid gap-6 lg:grid-cols-3">
        <div class="space-y-6 lg:col-span-2">
          <!-- Progresso -->
          <section class="card p-6 animate-fade-up">
            <div class="mb-4 flex items-center justify-between">
              <h2 class="section-title">Andamento</h2>
              <span class="muted flex items-center gap-1.5 text-xs"><span class="h-2 w-2 animate-pulse rounded-full bg-emerald-500"></span> ao vivo</span>
            </div>
            @if (s.status === 'Cancelled') {
              <p class="flex items-center gap-2 text-sm"><app-icon name="ban" class="text-red-600" /> Esta seleção foi cancelada em {{ fmt(s.cancelledAt) }}.</p>
            }
            <app-selection-progress [selection]="s" />
            @if (s.nominationDeadline || s.votingDeadline) {
              <div class="mt-4 flex flex-wrap gap-2 text-xs">
                @if (s.nominationDeadline) {
                  <span class="chip bg-paper dark:bg-graphite"><app-icon name="clock" [size]="13" /> Indicações até {{ fmt(s.nominationDeadline) }}</span>
                }
                @if (s.votingDeadline) {
                  <span class="chip bg-paper dark:bg-graphite"><app-icon name="clock" [size]="13" /> Votação até {{ fmt(s.votingDeadline) }}</span>
                }
              </div>
            }
            @if (s.notes) {
              <p class="mt-4 rounded-xl bg-paper p-3 text-sm italic dark:bg-graphite">“{{ s.notes }}”</p>
            }
          </section>

          <!-- Ações -->
          @if (hasAnyAction()) {
            <section class="card p-6 animate-fade-up" aria-label="Ações">
              <h2 class="section-title mb-1">O que fazer agora</h2>
              @if (s.status === 'AwaitingNominations' && s.viewer.isParticipant) {
                <p class="muted text-sm">As indicações dos demais ficam ocultas até a abertura da votação.</p>
              }
              @if (s.viewer.participantsWithoutEnoughOptions.length) {
                <div class="mt-3 flex gap-2 rounded-xl bg-red-50 p-3 text-sm text-red-800 dark:bg-red-950/40 dark:text-red-200" role="alert">
                  <app-icon name="alert" [size]="18" />
                  <span>Opções insuficientes para: <strong>{{ s.viewer.participantsWithoutEnoughOptions.join(', ') }}</strong>.
                    Cada participante precisa de pelo menos três livros elegíveis (que não tenha indicado). Reabra as indicações para correção.</span>
                </div>
              }
              <div class="mt-4 flex flex-wrap gap-2">
                @if (can('nominate')) {
                  <a [routerLink]="['nominate']" class="btn-primary"><app-icon name="book" [size]="18" />
                    {{ s.viewer.hasNominated ? 'Editar minhas indicações' : 'Indicar meus 3 livros' }}</a>
                }
                @if (can('vote')) {
                  <a [routerLink]="['vote']" class="btn-primary"><app-icon name="vote" [size]="18" />
                    {{ s.viewer.hasVoted ? 'Alterar meu voto' : 'Votar no meu Top 3' }}</a>
                }
                @if (can('startVoting')) {
                  <button type="button" class="btn-primary" [disabled]="busy()" (click)="startVoting()">
                    <app-icon name="play" [size]="18" /> Iniciar votação</button>
                }
                @if (can('finish')) {
                  <button type="button" class="btn-primary" [disabled]="busy()" (click)="finish()">
                    <app-icon name="trophy" [size]="18" /> Revelar resultado</button>
                }
                @if (can('viewResults')) {
                  <a [routerLink]="['results']" class="btn-primary"><app-icon name="trophy" [size]="18" /> Ver resultado</a>
                }
                @if (can('reopenNominations') && s.status === 'NominationsCompleted') {
                  <button type="button" class="btn-secondary" [disabled]="busy()" (click)="reopen()">
                    <app-icon name="refresh" [size]="18" /> Reabrir indicações</button>
                }
                @if (can('cancel')) {
                  <button type="button" class="btn-ghost text-red-700 dark:text-red-400" [disabled]="busy()" (click)="cancel()">
                    <app-icon name="ban" [size]="18" /> Cancelar seleção</button>
                }
              </div>
            </section>
          }

          <!-- Livros indicados (após abertura da votação) -->
          @if (can('viewOptions')) {
            <section class="animate-fade-up" aria-labelledby="nominated-books">
              <h2 id="nominated-books" class="section-title mb-3">Livros indicados</h2>
              @if (options(); as list) {
                <div class="grid gap-3 sm:grid-cols-2">
                  @for (o of list; track o.book.id) {
                    <article class="card flex gap-3 p-3">
                      <app-book-cover class="w-16 shrink-0" [url]="o.book.coverImageUrl" [title]="o.book.title" [author]="o.book.author" [width]="64" />
                      <div class="min-w-0">
                        <h3 class="truncate font-semibold">{{ o.book.title }}</h3>
                        <p class="muted truncate text-sm">{{ o.book.author }} · {{ o.book.pageCount }} p.</p>
                        <div class="mt-1.5 flex flex-wrap gap-1">
                          @if (o.nominatedByMe) {
                            <span class="chip bg-amber-soft text-amber-deep dark:bg-amber-brand/20 dark:text-amber-soft">Indicado por você</span>
                          }
                          @if (o.nominationCount > 1) {
                            <span class="chip bg-paper dark:bg-graphite">{{ o.nominationCount }} indicações</span>
                          }
                        </div>
                        @if (o.nominators) {
                          <p class="muted mt-1 text-xs">por {{ joinNames(o.nominators) }}</p>
                        }
                      </div>
                    </article>
                  }
                </div>
              } @else {
                <app-skeleton [count]="2" />
              }
            </section>
          }
        </div>

        <!-- Participantes -->
        <aside class="card h-fit p-6 animate-fade-up" aria-labelledby="participants">
          <h2 id="participants" class="section-title">Participantes</h2>
          <p class="muted mb-4 text-sm">{{ phaseLabel() }}</p>
          <ul class="space-y-2.5">
            @for (p of s.participants; track p.userId) {
              <li class="flex items-center gap-3">
                <app-avatar [name]="p.name" [url]="p.profileImageUrl" [size]="34" />
                <span class="min-w-0 flex-1 truncate text-sm font-medium">{{ p.name }}</span>
                @if (participated(p)) {
                  <span class="chip bg-emerald-100 text-emerald-800 dark:bg-emerald-900/40 dark:text-emerald-200">
                    <app-icon name="check" [size]="12" [stroke]="3" /> Participação concluída</span>
                } @else {
                  <span class="chip bg-paper text-cocoa/70 dark:bg-graphite dark:text-paper/60">
                    <app-icon name="clock" [size]="12" /> Aguardando participação</span>
                }
              </li>
            }
          </ul>
          <p class="muted mt-4 text-xs">O conteúdo das indicações e dos votos individuais nunca é exibido.</p>
        </aside>
      </div>
    } @else {
      <app-skeleton variant="page" />
    }
  `,
})
export class SelectionDetailPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly confirm = inject(ConfirmService);
  private readonly realtime = inject(RealtimeService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly id = input.required<string>();
  readonly selection = signal<SelectionDetail | null>(null);
  readonly options = signal<NominationOption[] | null>(null);
  readonly busy = signal(false);
  readonly monthYear = monthYear;
  readonly fmt = formatDateTime;

  readonly hasAnyAction = computed(() => {
    const a = this.selection()?.viewer.availableActions ?? [];
    return a.some((x) => x !== 'viewOptions');
  });

  /** Na fase de indicações o status reflete as indicações; depois, os votos. */
  readonly nominationPhase = computed(() => {
    const status = this.selection()?.status;
    return status === 'AwaitingNominations' || status === 'NominationsCompleted';
  });
  readonly phaseLabel = computed(() => (this.nominationPhase() ? 'Status das indicações' : 'Status da votação'));

  ngOnInit(): void {
    this.load();
    this.realtime
      .selectionChanged(this.id())
      .pipe(debounceTime(250), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.load());
  }

  load(): void {
    this.api.selection(this.id()).subscribe({
      next: (s) => {
        this.selection.set(s);
        if (s.viewer.availableActions.includes('viewOptions')) {
          this.api.nominations(s.id).subscribe({ next: (o) => this.options.set(o), error: () => this.options.set([]) });
        }
      },
      error: (e) => {
        this.toast.error(e);
        this.router.navigate(['/selections']);
      },
    });
  }

  can(action: SelectionAction): boolean {
    return this.selection()?.viewer.availableActions.includes(action) ?? false;
  }

  participated(p: { hasNominated: boolean; hasVoted: boolean }): boolean {
    return this.nominationPhase() ? p.hasNominated : p.hasVoted;
  }

  joinNames = (list: { name: string }[]) => list.map((n) => n.name).join(', ');

  async startVoting(): Promise<void> {
    const ok = await this.confirm.ask({
      title: 'Iniciar votação?',
      message: 'As indicações serão bloqueadas e todos os livros ficarão visíveis para votação. Esta ação não pode ser desfeita.',
      confirmText: 'Iniciar votação',
    });
    if (ok) this.run(this.api.startVoting(this.id()), 'Votação aberta! Os participantes já podem votar.');
  }

  async reopen(): Promise<void> {
    const ok = await this.confirm.ask({
      title: 'Reabrir indicações?',
      message: 'Participantes com indicações repetidas (ou todos, se não houver repetições) precisarão revisar e reenviar suas indicações.',
      confirmText: 'Reabrir',
    });
    if (ok) this.run(this.api.reopenNominations(this.id(), null), 'Indicações reabertas.');
  }

  async cancel(): Promise<void> {
    const ok = await this.confirm.ask({
      title: 'Cancelar seleção?',
      message: 'A seleção será encerrada sem vencedor. Esta ação não pode ser desfeita.',
      confirmText: 'Cancelar seleção',
      cancelText: 'Voltar',
      danger: true,
    });
    if (ok) this.run(this.api.cancel(this.id()), 'Seleção cancelada.');
  }

  async finish(): Promise<void> {
    const ok = await this.confirm.ask({
      title: 'Revelar o resultado?',
      message: 'A apuração será feita agora e o resultado ficará registrado permanentemente. Os votos não poderão mais ser alterados.',
      confirmText: 'Revelar resultado',
    });
    if (!ok) return;
    this.busy.set(true);
    this.api.finish(this.id()).subscribe({
      next: () => this.router.navigate(['/selections', this.id(), 'results'], { queryParams: { reveal: 1 } }),
      error: (e) => {
        this.toast.error(e);
        this.busy.set(false);
      },
    });
  }

  private run(request: Observable<SelectionDetail>, success: string): void {
    this.busy.set(true);
    request.subscribe({
      next: (s) => {
        this.selection.set(s);
        this.toast.success(success);
        this.busy.set(false);
        this.load();
      },
      error: (e) => {
        this.toast.error(e);
        this.busy.set(false);
      },
    });
  }
}
