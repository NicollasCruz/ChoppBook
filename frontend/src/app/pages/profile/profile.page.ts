import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { formatDate } from '../../core/format';
import { ThemeService, ToastService } from '../../core/ui.services';
import { IconComponent } from '../../shared/icon.component';
import { AvatarComponent, PageHeaderComponent } from '../../shared/ui.components';

@Component({
  selector: 'app-profile-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, IconComponent, AvatarComponent, PageHeaderComponent],
  template: `
    <app-page-header title="Meu perfil" eyebrow="Conta" [subtitle]="'Membro desde ' + date(auth.user()?.createdAt)" />

    <div class="grid gap-6 lg:grid-cols-2">
      <section class="card p-6 animate-fade-up" aria-labelledby="profile-title">
        <h2 id="profile-title" class="section-title">Dados de exibição</h2>
        <div class="mt-5 flex items-center gap-5">
          <app-avatar [name]="auth.user()?.name ?? ''" [url]="auth.user()?.profileImageUrl" [size]="88" />
          <div class="space-y-2">
            <label class="btn-secondary cursor-pointer">
              <app-icon name="upload" [size]="16" /> {{ uploading() ? 'Enviando...' : 'Enviar foto' }}
              <input type="file" class="sr-only" accept="image/png,image/jpeg,image/webp" (change)="upload($event)" [disabled]="uploading()" />
            </label>
            @if (auth.user()?.profileImageUrl) {
              <button type="button" class="btn-ghost block text-xs" (click)="removePhoto()">Remover foto</button>
            }
            <p class="muted text-xs">JPG, PNG ou WEBP de até 2 MB. Opcional.</p>
          </div>
        </div>
        <form class="mt-6 space-y-4" [formGroup]="profile" (ngSubmit)="saveProfile()" novalidate>
          <div>
            <label class="label" for="name">Nome de exibição</label>
            <input id="name" class="input" formControlName="name" maxlength="80" />
            @if (profile.controls.name.touched && profile.controls.name.invalid) {
              <p class="field-error">Informe um nome com pelo menos 2 caracteres.</p>
            }
          </div>
          <div>
            <label class="label" for="email">E-mail</label>
            <input id="email" class="input" [value]="auth.user()?.email" disabled />
          </div>
          <button type="submit" class="btn-primary" [disabled]="savingProfile()">Salvar perfil</button>
        </form>
      </section>

      <div class="space-y-6">
        <section class="card p-6 animate-fade-up" aria-labelledby="password-title">
          <h2 id="password-title" class="section-title">Alterar senha</h2>
          <form class="mt-4 space-y-4" [formGroup]="password" (ngSubmit)="changePassword()" novalidate>
            <div>
              <label class="label" for="current">Senha atual</label>
              <input id="current" type="password" class="input" formControlName="currentPassword" autocomplete="current-password" />
            </div>
            <div>
              <label class="label" for="new">Nova senha</label>
              <input id="new" type="password" class="input" formControlName="newPassword" autocomplete="new-password" />
              <p class="muted mt-1 text-xs">Mínimo de 8 caracteres, com letras minúsculas e números.</p>
            </div>
            <button type="submit" class="btn-secondary" [disabled]="savingPassword()">Alterar senha</button>
          </form>
        </section>

        <section class="card flex items-center justify-between gap-4 p-6 animate-fade-up">
          <div>
            <h2 class="section-title">Aparência</h2>
            <p class="muted text-sm">Modo {{ theme.dark() ? 'escuro' : 'claro' }} ativado.</p>
          </div>
          <button type="button" class="btn-secondary" (click)="theme.toggle()">
            <app-icon [name]="theme.dark() ? 'sun' : 'moon'" [size]="18" /> {{ theme.dark() ? 'Usar modo claro' : 'Usar modo escuro' }}
          </button>
        </section>

        <button type="button" class="btn-ghost w-full text-red-700 dark:text-red-400" (click)="auth.logout()">
          <app-icon name="logout" [size]="18" /> Sair da conta
        </button>
      </div>
    </div>
  `,
})
export class ProfilePage {
  readonly auth = inject(AuthService);
  readonly theme = inject(ThemeService);
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly fb = inject(FormBuilder).nonNullable;

  readonly uploading = signal(false);
  readonly savingProfile = signal(false);
  readonly savingPassword = signal(false);
  readonly date = formatDate;

  readonly profile = this.fb.group({
    name: [this.auth.user()?.name ?? '', [Validators.required, Validators.minLength(2), Validators.maxLength(80)]],
  });
  readonly password = this.fb.group({
    currentPassword: ['', Validators.required],
    newPassword: ['', [Validators.required, Validators.minLength(8), Validators.pattern(/^(?=.*\d)(?=.*[a-z]).*$/)]],
  });

  saveProfile(): void {
    this.profile.markAllAsTouched();
    if (this.profile.invalid) return;
    this.savingProfile.set(true);
    this.api.updateMe({ name: this.profile.getRawValue().name.trim(), profileImageUrl: null }).subscribe({
      next: (u) => {
        this.auth.updateUser(u);
        this.toast.success('Perfil atualizado.');
        this.savingProfile.set(false);
      },
      error: (e) => {
        this.toast.error(e);
        this.savingProfile.set(false);
      },
    });
  }

  upload(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;
    if (file.size > 2 * 1024 * 1024) {
      this.toast.error('A foto deve ter no máximo 2 MB.');
      return;
    }
    this.uploading.set(true);
    this.api.uploadAvatar(file).subscribe({
      next: (u) => {
        this.auth.updateUser(u);
        this.toast.success('Foto atualizada.');
        this.uploading.set(false);
      },
      error: (e) => {
        this.toast.error(e);
        this.uploading.set(false);
      },
    });
  }

  removePhoto(): void {
    this.api.updateMe({ name: this.auth.user()!.name, profileImageUrl: '' }).subscribe({
      next: (u) => {
        this.auth.updateUser(u);
        this.toast.success('Foto removida.');
      },
      error: (e) => this.toast.error(e),
    });
  }

  changePassword(): void {
    this.password.markAllAsTouched();
    if (this.password.invalid) {
      this.toast.error('A nova senha deve ter pelo menos 8 caracteres, com letras minúsculas e números.');
      return;
    }
    this.savingPassword.set(true);
    this.api.changePassword(this.password.getRawValue()).subscribe({
      next: () => {
        this.toast.success('Senha alterada com sucesso.');
        this.password.reset();
        this.savingPassword.set(false);
      },
      error: (e) => {
        this.toast.error(e);
        this.savingPassword.set(false);
      },
    });
  }
}
