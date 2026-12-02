import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { formatDate } from '../../core/format';
import { ClubSettings, User, UserRole } from '../../core/models';
import { ConfirmService, ToastService } from '../../core/ui.services';
import { IconComponent } from '../../shared/icon.component';
import { AvatarComponent, PageHeaderComponent, SkeletonComponent } from '../../shared/ui.components';

@Component({
  selector: 'app-members-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, IconComponent, PageHeaderComponent, AvatarComponent, SkeletonComponent],
  template: `
    <app-page-header title="Membros" eyebrow="Clube"
                     [subtitle]="auth.isAdmin() ? 'Gerencie quem faz parte do clube, permissões e configurações.' : 'Quem faz parte do clube.'" />

    <div class="grid gap-6" [class.lg:grid-cols-3]="auth.isAdmin()">
      <section class="lg:col-span-2" aria-label="Lista de membros">
        @if (members(); as list) {
          <ul class="space-y-3">
            @for (m of list; track m.id) {
              <li class="card flex flex-col gap-4 p-4 sm:flex-row sm:items-center animate-fade-up" [class.opacity-60]="!m.isActive">
                <div class="flex min-w-0 flex-1 items-center gap-3">
                  <app-avatar [name]="m.name" [url]="m.profileImageUrl" [size]="44" />
                  <div class="min-w-0">
                    <p class="flex flex-wrap items-center gap-2 font-semibold">
                      {{ m.name }}
                      @if (m.role === 'Admin') { <span class="chip bg-cocoa text-paper dark:bg-paper dark:text-cocoa">Administrador</span> }
                      @if (!m.isActive) { <span class="chip bg-zinc-200 text-zinc-700 dark:bg-zinc-700 dark:text-zinc-200">Inativo</span> }
                      @if (m.canCreateSelections && m.role !== 'Admin') { <span class="chip bg-amber-soft text-amber-deep dark:bg-amber-brand/20 dark:text-amber-soft">Cria seleções</span> }
                    </p>
                    <p class="muted truncate text-sm">{{ m.email || 'Membro desde ' + date(m.createdAt) }}</p>
                  </div>
                </div>
                @if (auth.isAdmin() && m.id !== auth.user()?.id) {
                  <div class="flex flex-wrap items-center gap-2 text-sm">
                    <select class="input !w-auto !py-1.5" [ngModel]="m.role" (ngModelChange)="update(m, { role: $event })" [attr.aria-label]="'Perfil de ' + m.name">
                      <option value="Member">Membro</option>
                      <option value="Admin">Administrador</option>
                    </select>
                    <label class="flex items-center gap-1.5 rounded-lg px-2 py-1.5 hover:bg-paper dark:hover:bg-graphite">
                      <input type="checkbox" class="h-4 w-4 accent-amber-brand" [checked]="m.canCreateSelections"
                             (change)="update(m, { canCreateSelections: !m.canCreateSelections })" /> Cria seleções
                    </label>
                    <button type="button" class="btn-ghost !px-2.5 !py-1.5 text-xs" (click)="toggleActive(m)">
                      <app-icon [name]="m.isActive ? 'ban' : 'check'" [size]="14" /> {{ m.isActive ? 'Desativar' : 'Reativar' }}
                    </button>
                  </div>
                }
              </li>
            }
          </ul>
        } @else {
          <app-skeleton [count]="5" />
        }
      </section>

      @if (auth.isAdmin()) {
        <aside class="card h-fit p-6" aria-labelledby="settings-title">
          <h2 id="settings-title" class="section-title flex items-center gap-2"><app-icon name="settings" /> Configurações do clube</h2>
          @if (settings(); as s) {
            <form class="mt-4 space-y-4" (ngSubmit)="saveSettings(s)">
              <div>
                <label class="label" for="club">Nome do clube</label>
                <input id="club" class="input" name="clubName" [(ngModel)]="s.clubName" required maxlength="80" />
              </div>
              <div class="grid grid-cols-2 gap-3">
                <div>
                  <label class="label" for="dmin">Mín. de páginas</label>
                  <input id="dmin" type="number" class="input" name="min" [(ngModel)]="s.defaultMinPages" min="1" />
                </div>
                <div>
                  <label class="label" for="dmax">Máx. de páginas</label>
                  <input id="dmax" type="number" class="input" name="max" [(ngModel)]="s.defaultMaxPages" min="1" />
                </div>
              </div>
              <label class="flex items-start gap-2 text-sm">
                <input type="checkbox" class="mt-0.5 h-4 w-4 accent-amber-brand" name="all" [(ngModel)]="s.membersCanCreateSelections" />
                Todos os membros podem criar seleções
              </label>
              <button type="submit" class="btn-primary w-full" [disabled]="savingSettings()">Salvar configurações</button>
            </form>
          }
        </aside>
      }
    </div>
  `,
})
export class MembersPage implements OnInit {
  readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly confirm = inject(ConfirmService);

  readonly members = signal<User[] | null>(null);
  readonly settings = signal<ClubSettings | null>(null);
  readonly savingSettings = signal(false);
  readonly date = formatDate;

  ngOnInit(): void {
    this.load();
    if (this.auth.isAdmin()) this.api.settings().subscribe({ next: (s) => this.settings.set({ ...s }) });
  }

  load(): void {
    this.api.users().subscribe({ next: (u) => this.members.set(u), error: (e) => this.toast.error(e) });
  }

  update(m: User, patch: Partial<{ role: UserRole; isActive: boolean; canCreateSelections: boolean }>): void {
    const body = { role: m.role, isActive: m.isActive, canCreateSelections: m.canCreateSelections, ...patch };
    this.api.adminUpdateUser(m.id, body).subscribe({
      next: (updated) => {
        this.members.update((list) => (list ?? []).map((x) => (x.id === updated.id ? updated : x)));
        this.toast.success(`${updated.name} atualizado.`);
      },
      error: (e) => {
        this.toast.error(e);
        this.load();
      },
    });
  }

  async toggleActive(m: User): Promise<void> {
    if (m.isActive) {
      const ok = await this.confirm.ask({
        title: `Desativar ${m.name}?`,
        message: 'O membro perde o acesso imediatamente e não poderá participar de novas seleções. É possível reativar depois.',
        confirmText: 'Desativar',
        danger: true,
      });
      if (!ok) return;
    }
    this.update(m, { isActive: !m.isActive });
  }

  saveSettings(s: ClubSettings): void {
    if (Number(s.defaultMaxPages) < Number(s.defaultMinPages)) {
      this.toast.error('O máximo de páginas deve ser maior ou igual ao mínimo.');
      return;
    }
    this.savingSettings.set(true);
    this.api
      .updateSettings({ ...s, defaultMinPages: Number(s.defaultMinPages), defaultMaxPages: Number(s.defaultMaxPages) })
      .subscribe({
        next: (saved) => {
          this.settings.set({ ...saved });
          this.toast.success('Configurações salvas.');
          this.savingSettings.set(false);
          this.load();
        },
        error: (e) => {
          this.toast.error(e);
          this.savingSettings.set(false);
        },
      });
  }
}
