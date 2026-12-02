import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { forkJoin } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { formatDateTime } from '../../core/format';
import { MyVote, SelectionDetail, VotingOption } from '../../core/models';
import { ConfirmService, ToastService } from '../../core/ui.services';
import { IconComponent } from '../../shared/icon.component';
import { BookCoverComponent, PageHeaderComponent, SkeletonComponent } from '../../shared/ui.components';

const POINTS = [3, 2, 1];
const PLACES = ['1º lugar', '2º lugar', '3º lugar'];

@Component({
  selector: 'app-vote-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CdkDropList, CdkDrag, CdkDragHandle, IconComponent, PageHeaderComponent, BookCoverComponent, SkeletonComponent],
  template: `
    @if (selection() && myVote(); as mv) {
      <app-page-header title="Seu Top 3" [eyebrow]="selection()!.title" [backLink]="'/selections/' + id()" backLabel="Voltar para a seleção"
                       subtitle="Escolha três livros e ordene por preferência. 1º = 3 pontos, 2º = 2 pontos, 3º = 1 ponto." />

      @if (!mv.canEdit) {
        <div class="card mb-6 flex items-center gap-3 p-4 text-sm">
          <app-icon name="lock" class="text-amber-brand" /> A votação está encerrada. Seu voto não pode mais ser alterado.
        </div>
      } @else if (mv.submittedAt) {
        <div class="card mb-6 flex items-center gap-3 p-4 text-sm">
          <app-icon name="check" class="text-emerald-600" /> Voto registrado em {{ fmt(mv.submittedAt) }}. Você pode alterá-lo enquanto a votação estiver aberta.
        </div>
      }

      <div class="grid gap-6 lg:grid-cols-5">
        <!-- Opções -->
        <section class="lg:col-span-3" aria-labelledby="options-title">
          <h2 id="options-title" class="section-title mb-1">Livros indicados</h2>
          <p class="muted mb-4 text-sm">A ordem é aleatória. Pontuações e votos dos demais ficam ocultos até a revelação.</p>
          <div class="space-y-3">
            @for (o of options(); track o.book.id) {
              <article class="card flex gap-4 p-4 transition animate-fade-up" [class.opacity-55]="!o.isEligible"
                       [class.ring-2]="isPicked(o.book.id)" [class.ring-amber-brand]="isPicked(o.book.id)">
                <app-book-cover class="w-20 shrink-0" [url]="o.book.coverImageUrl" [title]="o.book.title" [author]="o.book.author" [width]="80" />
                <div class="min-w-0 flex-1">
                  <h3 class="font-semibold leading-tight">{{ o.book.title }}</h3>
                  <p class="muted text-sm">{{ o.book.author }} · {{ o.book.pageCount }} páginas</p>
                  @if (o.book.synopsis) {
                    <p class="muted mt-2 text-sm" [class.line-clamp-2]="!expanded().has(o.book.id)">{{ o.book.synopsis }}</p>
                  }
                  @for (j of o.justifications; track $index) {
                    <p class="mt-2 border-l-2 border-amber-brand/60 pl-2 text-sm italic" [class.hidden]="!expanded().has(o.book.id) && $index > 0">“{{ j }}”</p>
                  }
                  <div class="mt-3 flex flex-wrap items-center gap-2">
                    @if (!o.isEligible) {
                      <span class="chip bg-paper dark:bg-graphite"><app-icon name="lock" [size]="12" /> Indicado por você</span>
                    } @else if (isPicked(o.book.id)) {
                      <button type="button" class="btn-secondary !py-1.5 text-xs" [disabled]="!mv.canEdit" (click)="remove(o.book.id)">
                        <app-icon name="x" [size]="14" /> Remover do Top 3</button>
                    } @else {
                      <button type="button" class="btn-primary !py-1.5 text-xs" [disabled]="!mv.canEdit || picked().length >= 3" (click)="add(o)">
                        <app-icon name="plus" [size]="14" /> Adicionar ao Top 3</button>
                    }
                    @if (o.book.synopsis || o.justifications.length > 1) {
                      <button type="button" class="text-xs font-semibold text-amber-brand hover:underline" (click)="toggleExpand(o.book.id)">
                        {{ expanded().has(o.book.id) ? 'Ver menos' : 'Ver mais' }}</button>
                    }
                  </div>
                </div>
              </article>
            }
          </div>
        </section>

        <!-- Ranking -->
        <aside class="lg:col-span-2">
          <div class="card sticky top-20 p-5 lg:top-6">
            <h2 class="section-title">Minha cédula</h2>
            <p class="muted mb-4 text-sm">Arraste para reordenar ou use as setas.</p>
            <ol cdkDropList (cdkDropListDropped)="drop($event)" [cdkDropListDisabled]="!mv.canEdit" class="space-y-2" aria-label="Top 3">
              @for (o of picked(); track o.book.id; let i = $index) {
                <li cdkDrag class="flex items-center gap-3 rounded-xl border border-cocoa/10 bg-paper p-2.5 dark:border-graphite-line dark:bg-graphite">
                  <span cdkDragHandle class="cursor-grab text-cocoa/40 active:cursor-grabbing dark:text-paper/40" aria-hidden="true"><app-icon name="grip" [size]="18" /></span>
                  <span class="flex h-9 w-9 shrink-0 flex-col items-center justify-center rounded-lg bg-amber-brand text-white">
                    <span class="text-sm leading-none font-bold">{{ i + 1 }}º</span>
                    <span class="text-[9px] leading-none opacity-90">{{ points[i] }} pts</span>
                  </span>
                  <span class="min-w-0 flex-1">
                    <span class="block truncate text-sm font-semibold">{{ o.book.title }}</span>
                    <span class="muted block truncate text-xs">{{ o.book.author }}</span>
                  </span>
                  @if (mv.canEdit) {
                    <span class="flex flex-col">
                      <button type="button" class="rounded p-0.5 hover:bg-cocoa/10 disabled:opacity-30" [disabled]="i === 0" (click)="move(i, -1)"
                              [attr.aria-label]="'Subir ' + o.book.title"><app-icon name="chevron-up" [size]="16" /></button>
                      <button type="button" class="rounded p-0.5 hover:bg-cocoa/10 disabled:opacity-30" [disabled]="i === picked().length - 1" (click)="move(i, 1)"
                              [attr.aria-label]="'Descer ' + o.book.title"><app-icon name="chevron-down" [size]="16" /></button>
                    </span>
                    <button type="button" class="rounded p-1 text-cocoa/50 hover:bg-cocoa/10 dark:text-paper/50" (click)="remove(o.book.id)"
                            [attr.aria-label]="'Remover ' + o.book.title"><app-icon name="x" [size]="16" /></button>
                  }
                </li>
              }
              @for (empty of emptyPlaces(); track empty) {
                <li class="flex items-center gap-3 rounded-xl border-2 border-dashed border-cocoa/15 p-3 text-sm text-cocoa/45 dark:border-graphite-line dark:text-paper/40">
                  <span class="flex h-9 w-9 items-center justify-center rounded-lg bg-cocoa/5 font-bold dark:bg-white/5">{{ empty + 1 }}º</span>
                  Escolha um livro
                </li>
              }
            </ol>
            @if (mv.canEdit) {
              <button type="button" class="btn-primary mt-5 w-full" [disabled]="picked().length !== 3 || saving()" (click)="submit()">
                <app-icon name="vote" [size]="18" /> {{ saving() ? 'Enviando...' : mv.submittedAt ? 'Atualizar voto' : 'Confirmar voto' }}
              </button>
              <p class="muted mt-2 text-center text-xs">Você distribui exatamente 6 pontos.</p>
            }
          </div>
        </aside>
      </div>
    } @else {
      <app-skeleton variant="cards" [count]="4" />
    }
  `,
})
export class VotePage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly confirm = inject(ConfirmService);
  private readonly router = inject(Router);

  readonly id = input.required<string>();
  readonly selection = signal<SelectionDetail | null>(null);
  readonly options = signal<VotingOption[]>([]);
  readonly myVote = signal<MyVote | null>(null);
  readonly picked = signal<VotingOption[]>([]);
  readonly expanded = signal(new Set<string>());
  readonly saving = signal(false);
  readonly points = POINTS;
  readonly fmt = formatDateTime;
  readonly emptyPlaces = computed(() => [0, 1, 2].slice(this.picked().length));

  ngOnInit(): void {
    forkJoin([this.api.selection(this.id()), this.api.votingOptions(this.id()), this.api.myVote(this.id())]).subscribe({
      next: ([s, options, vote]) => {
        if (!s.viewer.isParticipant) {
          this.toast.error('Você não é participante desta seleção.');
          this.router.navigate(['/selections', this.id()]);
          return;
        }
        this.selection.set(s);
        this.options.set(options);
        this.myVote.set(vote);
        const byId = new Map(options.map((o) => [o.book.id, o]));
        this.picked.set(
          [...vote.votes].sort((a, b) => a.position - b.position).map((v) => byId.get(v.bookId)).filter((o): o is VotingOption => !!o),
        );
      },
      error: (e) => {
        this.toast.error(e);
        this.router.navigate(['/selections', this.id()]);
      },
    });
  }

  isPicked(bookId: string): boolean {
    return this.picked().some((p) => p.book.id === bookId);
  }

  add(o: VotingOption): void {
    if (!o.isEligible || this.picked().length >= 3 || this.isPicked(o.book.id)) return;
    this.picked.update((list) => [...list, o]);
  }

  remove(bookId: string): void {
    this.picked.update((list) => list.filter((p) => p.book.id !== bookId));
  }

  move(index: number, delta: number): void {
    const list = [...this.picked()];
    moveItemInArray(list, index, index + delta);
    this.picked.set(list);
  }

  drop(event: CdkDragDrop<VotingOption[]>): void {
    const list = [...this.picked()];
    moveItemInArray(list, event.previousIndex, event.currentIndex);
    this.picked.set(list);
  }

  toggleExpand(bookId: string): void {
    const next = new Set(this.expanded());
    if (next.has(bookId)) next.delete(bookId);
    else next.add(bookId);
    this.expanded.set(next);
  }

  async submit(): Promise<void> {
    const picked = this.picked();
    if (picked.length !== 3) return;

    const ok = await this.confirm.ask({
      title: 'Confirmar seu voto?',
      message: 'Confira sua ordem de preferência. Você poderá alterar o voto enquanto a votação estiver aberta.',
      confirmText: 'Confirmar voto',
      details: picked.map((p, i) => `${p.book.title} — ${POINTS[i]} ${POINTS[i] === 1 ? 'ponto' : 'pontos'} (${PLACES[i]})`),
    });
    if (!ok) return;

    this.saving.set(true);
    this.api.submitVote(this.id(), picked.map((p, i) => ({ bookId: p.book.id, position: i + 1 }))).subscribe({
      next: () => {
        this.toast.success('Voto registrado! Obrigado por participar.');
        this.router.navigate(['/selections', this.id()]);
      },
      error: (e) => {
        this.toast.error(e);
        this.saving.set(false);
      },
    });
  }
}
