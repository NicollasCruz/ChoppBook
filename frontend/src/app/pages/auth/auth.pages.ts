import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage, ToastService } from '../../core/ui.services';
import { IconComponent } from '../../shared/icon.component';

const passwordValidators = [Validators.required, Validators.minLength(8), Validators.pattern(/^(?=.*\d)(?=.*[a-z]).*$/)];

@Component({
  selector: 'app-login-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, IconComponent],
  template: `
    <h1 class="text-3xl font-semibold">Bem-vindo de volta</h1>
    <p class="muted mt-1">Entre para ver o que o clube está lendo.</p>

    <form class="mt-8 space-y-4" [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <div>
        <label class="label" for="email">E-mail</label>
        <input id="email" type="email" class="input" formControlName="email" autocomplete="email" placeholder="voce@exemplo.com" />
        @if (form.controls.email.touched && form.controls.email.invalid) {
          <p class="field-error">Informe um e-mail válido.</p>
        }
      </div>
      <div>
        <div class="flex items-center justify-between">
          <label class="label" for="password">Senha</label>
          <a routerLink="/forgot-password" class="mb-1.5 text-xs font-semibold text-amber-brand hover:underline">Esqueci minha senha</a>
        </div>
        <input id="password" type="password" class="input" formControlName="password" autocomplete="current-password" />
        @if (form.controls.password.touched && form.controls.password.invalid) {
          <p class="field-error">Informe sua senha.</p>
        }
      </div>
      @if (error()) {
        <p class="rounded-xl bg-red-50 px-3 py-2 text-sm text-red-800 dark:bg-red-950/50 dark:text-red-200" role="alert">{{ error() }}</p>
      }
      <button type="submit" class="btn-primary w-full" [disabled]="loading()">
        @if (loading()) { Entrando... } @else { <app-icon name="arrow-right" [size]="18" /> Entrar }
      </button>
    </form>
    <p class="muted mt-6 text-center text-sm">
      Ainda não tem conta? <a routerLink="/register" class="font-semibold text-amber-brand hover:underline">Cadastre-se</a>
    </p>
  `,
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly returnUrl = input<string>();
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    this.loading.set(true);
    this.error.set(null);
    const { email, password } = this.form.getRawValue();
    this.auth.login(email, password).subscribe({
      next: () => this.router.navigateByUrl(this.returnUrl() || '/dashboard'),
      error: (e) => {
        this.error.set(errorMessage(e, 'Não foi possível entrar.'));
        this.loading.set(false);
      },
    });
  }
}

@Component({
  selector: 'app-register-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <h1 class="text-3xl font-semibold">Entre para o clube</h1>
    <p class="muted mt-1">Crie sua conta para indicar e votar nos próximos livros.</p>

    <form class="mt-8 space-y-4" [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <div>
        <label class="label" for="name">Nome de exibição</label>
        <input id="name" class="input" formControlName="name" autocomplete="name" placeholder="Como o clube vai te chamar" />
        @if (form.controls.name.touched && form.controls.name.invalid) {
          <p class="field-error">Informe um nome com pelo menos 2 caracteres.</p>
        }
      </div>
      <div>
        <label class="label" for="email">E-mail</label>
        <input id="email" type="email" class="input" formControlName="email" autocomplete="email" />
        @if (form.controls.email.touched && form.controls.email.invalid) {
          <p class="field-error">Informe um e-mail válido.</p>
        }
      </div>
      <div>
        <label class="label" for="password">Senha</label>
        <input id="password" type="password" class="input" formControlName="password" autocomplete="new-password" />
        <p class="muted mt-1 text-xs">Mínimo de 8 caracteres, com letras minúsculas e números.</p>
        @if (form.controls.password.touched && form.controls.password.invalid) {
          <p class="field-error">A senha não atende aos requisitos.</p>
        }
      </div>
      @if (error()) {
        <p class="rounded-xl bg-red-50 px-3 py-2 text-sm text-red-800 dark:bg-red-950/50 dark:text-red-200" role="alert">{{ error() }}</p>
      }
      <button type="submit" class="btn-primary w-full" [disabled]="loading()">
        {{ loading() ? 'Criando conta...' : 'Criar conta' }}
      </button>
    </form>
    <p class="muted mt-6 text-center text-sm">
      Já tem conta? <a routerLink="/login" class="font-semibold text-amber-brand hover:underline">Entrar</a>
    </p>
  `,
})
export class RegisterPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  readonly form = inject(FormBuilder).nonNullable.group({
    name: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(80)]],
    email: ['', [Validators.required, Validators.email]],
    password: ['', passwordValidators],
  });

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    this.loading.set(true);
    this.error.set(null);
    const { name, email, password } = this.form.getRawValue();
    this.auth.register(name.trim(), email.trim(), password).subscribe({
      next: (user) => {
        this.toast.success(`Bem-vindo ao clube, ${user.name}!`);
        this.router.navigateByUrl('/dashboard');
      },
      error: (e) => {
        this.error.set(errorMessage(e, 'Não foi possível criar a conta.'));
        this.loading.set(false);
      },
    });
  }
}

@Component({
  selector: 'app-forgot-password-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, IconComponent],
  template: `
    <h1 class="text-3xl font-semibold">Recuperar senha</h1>
    @if (!sent()) {
      <p class="muted mt-1">Informe seu e-mail e enviaremos um link para criar uma nova senha.</p>
      <form class="mt-8 space-y-4" [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <div>
          <label class="label" for="email">E-mail</label>
          <input id="email" type="email" class="input" formControlName="email" autocomplete="email" />
          @if (form.controls.email.touched && form.controls.email.invalid) {
            <p class="field-error">Informe um e-mail válido.</p>
          }
        </div>
        <button type="submit" class="btn-primary w-full" [disabled]="loading()">
          {{ loading() ? 'Enviando...' : 'Enviar link' }}
        </button>
      </form>
    } @else {
      <div class="card mt-8 flex gap-3 p-4 text-sm animate-fade-up">
        <app-icon name="mail" class="text-amber-brand" />
        <p>Se o e-mail estiver cadastrado, você receberá um link para redefinir a senha em instantes.</p>
      </div>
    }
    <p class="muted mt-6 text-center text-sm"><a routerLink="/login" class="font-semibold text-amber-brand hover:underline">Voltar para o login</a></p>
  `,
})
export class ForgotPasswordPage {
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  readonly loading = signal(false);
  readonly sent = signal(false);
  readonly form = inject(FormBuilder).nonNullable.group({ email: ['', [Validators.required, Validators.email]] });

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    this.loading.set(true);
    this.auth.forgotPassword(this.form.getRawValue().email.trim()).subscribe({
      next: () => this.sent.set(true),
      error: (e) => {
        this.toast.error(e);
        this.loading.set(false);
      },
    });
  }
}

@Component({
  selector: 'app-reset-password-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <h1 class="text-3xl font-semibold">Criar nova senha</h1>
    <p class="muted mt-1">Escolha uma nova senha para {{ email() || 'sua conta' }}.</p>
    <form class="mt-8 space-y-4" [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <div>
        <label class="label" for="password">Nova senha</label>
        <input id="password" type="password" class="input" formControlName="password" autocomplete="new-password" />
        <p class="muted mt-1 text-xs">Mínimo de 8 caracteres, com letras minúsculas e números.</p>
        @if (form.controls.password.touched && form.controls.password.invalid) {
          <p class="field-error">A senha não atende aos requisitos.</p>
        }
      </div>
      <button type="submit" class="btn-primary w-full" [disabled]="loading() || !token() || !email()">
        {{ loading() ? 'Salvando...' : 'Salvar nova senha' }}
      </button>
      @if (!token() || !email()) {
        <p class="field-error">Link inválido. Solicite uma nova recuperação de senha.</p>
      }
    </form>
    <p class="muted mt-6 text-center text-sm"><a routerLink="/login" class="font-semibold text-amber-brand hover:underline">Voltar para o login</a></p>
  `,
})
export class ResetPasswordPage {
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);
  readonly email = input<string>('');
  readonly token = input<string>('');
  readonly loading = signal(false);
  readonly form = inject(FormBuilder).nonNullable.group({ password: ['', passwordValidators] });

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    this.loading.set(true);
    this.auth.resetPassword(this.email(), this.token(), this.form.getRawValue().password).subscribe({
      next: () => {
        this.toast.success('Senha alterada! Entre com a nova senha.');
        this.router.navigateByUrl('/login');
      },
      error: (e) => {
        this.toast.error(e);
        this.loading.set(false);
      },
    });
  }
}
