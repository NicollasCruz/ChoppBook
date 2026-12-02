import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { forkJoin } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { MONTHS, localInputToIso } from '../../core/format';
import { User } from '../../core/models';
import { ToastService } from '../../core/ui.services';
import { IconComponent } from '../../shared/icon.component';
import { AvatarComponent, PageHeaderComponent, SkeletonComponent } from '../../shared/ui.components';

@Component({
  selector: 'app-selection-new-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, PageHeaderComponent, AvatarComponent, IconComponent, SkeletonComponent],
  template: `
    <app-page-header title="Nova seleção" subtitle="Defina as regras da rodada. Os participantes ficam fixos até o fim."
                     backLink="/selections" backLabel="Seleções" />

    @if (members(); as list) {
      <form class="grid gap-6 lg:grid-cols-3" [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <div class="card space-y-5 p-6 lg:col-span-2 animate-fade-up">
          <div>
            <label class="label" for="title">Nome da seleção</label>
            <input id="title" class="input" formControlName="title" maxlength="120" />
            @if (form.controls.title.touched && form.controls.title.invalid) {
              <p class="field-error">Informe o nome da seleção.</p>
            }
          </div>
          <div class="grid gap-4 sm:grid-cols-2">
            <div>
              <label class="label" for="month">Mês de referência</label>
              <select id="month" class="input" formControlName="referenceMonth">
                @for (m of months; track $index) { <option [ngValue]="$index + 1">{{ m }}</option> }
              </select>
            </div>
            <div>
              <label class="label" for="year">Ano</label>
              <input id="year" type="number" class="input" formControlName="referenceYear" min="2000" max="2100" />
            </div>
          </div>
          <div class="grid gap-4 sm:grid-cols-2">
            <div>
              <label class="label" for="min">Mínimo de páginas</label>
              <input id="min" type="number" class="input" formControlName="minPages" min="1" />
            </div>
            <div>
              <label class="label" for="max">Máximo de páginas</label>
              <input id="max" type="number" class="input" formControlName="maxPages" min="1" />
            </div>
          </div>
          <div class="grid gap-4 sm:grid-cols-2">
            <div>
              <label class="label" for="nd">Prazo para indicações <span class="muted font-normal">(opcional)</span></label>
              <input id="nd" type="datetime-local" class="input" formControlName="nominationDeadline" />
            </div>
            <div>
              <label class="label" for="vd">Prazo para votação <span class="muted font-normal">(opcional)</span></label>
              <input id="vd" type="datetime-local" class="input" formControlName="votingDeadline" />
            </div>
          </div>
          <div>
            <label class="label" for="notes">Observações</label>
            <textarea id="notes" rows="3" class="input" formControlName="notes" maxlength="2000"
                      placeholder="Tema do mês, combinados do encontro..."></textarea>
          </div>
        </div>

        <div class="card flex flex-col p-6 animate-fade-up">
          <div class="flex items-center justify-between">
            <h2 class="section-title">Participantes</h2>
            <span class="chip bg-amber-soft text-amber-deep dark:bg-amber-brand/20 dark:text-amber-soft">{{ selected().size }} selecionados</span>
          </div>
          <p class="muted mt-1 text-sm">Cada participante indicará 3 livros e votará em seu Top 3.</p>
          <div class="mt-3 flex gap-2 text-xs">
            <button type="button" class="font-semibold text-amber-brand hover:underline" (click)="selectAll(list)">Selecionar todos</button>
            <span class="muted">·</span>
            <button type="button" class="font-semibold text-amber-brand hover:underline" (click)="clear()">Limpar</button>
          </div>
          <ul class="mt-3 max-h-96 flex-1 space-y-1 overflow-y-auto">
            @for (m of list; track m.id) {
              <li>
                <label class="flex cursor-pointer items-center gap-3 rounded-xl px-2 py-2 transition hover:bg-paper dark:hover:bg-graphite">
                  <input type="checkbox" class="h-4 w-4 accent-amber-brand" [checked]="selected().has(m.id)" (change)="toggle(m.id)" />
                  <app-avatar [name]="m.name" [url]="m.profileImageUrl" [size]="30" />
                  <span class="text-sm font-medium">{{ m.name }}</span>
                </label>
              </li>
            }
          </ul>
          @if (submitted() && selected().size < 2) { <p class="field-error">Selecione pelo menos 2 participantes.</p> }
          <button type="submit" class="btn-primary mt-5 w-full" [disabled]="saving()">
            <app-icon name="sparkles" [size]="18" /> {{ saving() ? 'Criando...' : 'Criar seleção' }}
          </button>
        </div>
      </form>
    } @else {
      <app-skeleton variant="page" />
    }
  `,
})
export class SelectionNewPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  readonly months = MONTHS;
  readonly members = signal<User[] | null>(null);
  readonly selected = signal(new Set<string>());
  readonly saving = signal(false);
  readonly submitted = signal(false);

  private readonly now = new Date();
  readonly form = inject(FormBuilder).group({
    title: [`Leitura de ${MONTHS[this.now.getMonth()]}`, [Validators.required, Validators.maxLength(120)]],
    referenceMonth: [this.now.getMonth() + 1, Validators.required],
    referenceYear: [this.now.getFullYear(), [Validators.required, Validators.min(2000), Validators.max(2100)]],
    minPages: [200, [Validators.required, Validators.min(1)]],
    maxPages: [300, [Validators.required, Validators.min(1)]],
    nominationDeadline: [''],
    votingDeadline: [''],
    notes: [''],
  });

  ngOnInit(): void {
    forkJoin([this.api.users(), this.api.settings()]).subscribe({
      next: ([users, settings]) => {
        const active = users.filter((u) => u.isActive);
        this.members.set(active);
        this.selectAll(active);
        this.form.patchValue({ minPages: settings.defaultMinPages, maxPages: settings.defaultMaxPages });
      },
      error: (e) => this.toast.error(e),
    });
    // Atualiza o título quando o mês muda e o usuário não personalizou o nome.
    this.form.controls.referenceMonth.valueChanges.subscribe((m) => {
      const title = this.form.controls.title.value ?? '';
      if (m && /^Leitura de \S+$/.test(title)) this.form.controls.title.setValue(`Leitura de ${MONTHS[Number(m) - 1]}`);
    });
  }

  selectAll(list: User[]): void {
    this.selected.set(new Set(list.map((u) => u.id)));
  }

  toggle(id: string): void {
    const next = new Set(this.selected());
    if (next.has(id)) next.delete(id);
    else next.add(id);
    this.selected.set(next);
  }

  submit(): void {
    this.submitted.set(true);
    this.form.markAllAsTouched();
    const v = this.form.getRawValue();
    if (this.form.invalid || this.selected().size < 2) return;
    if (Number(v.maxPages) < Number(v.minPages)) {
      this.toast.error('O máximo de páginas deve ser maior ou igual ao mínimo.');
      return;
    }

    this.saving.set(true);
    this.api
      .createSelection({
        title: v.title!.trim(),
        referenceMonth: Number(v.referenceMonth),
        referenceYear: Number(v.referenceYear),
        participantIds: [...this.selected()],
        minPages: Number(v.minPages),
        maxPages: Number(v.maxPages),
        nominationDeadline: localInputToIso(v.nominationDeadline),
        votingDeadline: localInputToIso(v.votingDeadline),
        notes: v.notes?.trim() || null,
      })
      .subscribe({
        next: (s) => {
          this.toast.success('Seleção criada! Hora das indicações.');
          this.router.navigate(['/selections', s.id]);
        },
        error: (e) => {
          this.toast.error(e);
          this.saving.set(false);
        },
      });
  }

  clear(): void {
    this.selected.set(new Set());
  }
}
