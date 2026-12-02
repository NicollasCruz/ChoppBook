import { ChangeDetectionStrategy, Component, OnDestroy, OnInit, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { RealtimeService } from '../core/realtime.service';
import { ThemeService } from '../core/ui.services';
import { IconComponent } from '../shared/icon.component';
import { AvatarComponent } from '../shared/ui.components';

interface NavItem {
  path: string;
  label: string;
  short: string;
  icon: string;
}

/** Layout autenticado: menu lateral no desktop e barra inferior compacta no celular. */
@Component({
  selector: 'app-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, IconComponent, AvatarComponent],
  template: `
    <div class="min-h-dvh lg:flex">
      <!-- Menu lateral (desktop) -->
      <aside class="sticky top-0 hidden h-dvh w-64 shrink-0 flex-col border-r border-cocoa/10 bg-cocoa text-paper lg:flex dark:border-graphite-line dark:bg-[#141416]">
        <a routerLink="/dashboard" class="flex items-center gap-3 px-6 pt-7 pb-8">
          <span class="flex h-10 w-10 items-center justify-center rounded-xl bg-amber-brand text-white shadow-lg shadow-amber-brand/30">
            <app-icon name="book" [size]="22" />
          </span>
          <span>
            <span class="block font-serif text-2xl font-semibold leading-none">ChoppBook</span>
            <span class="text-xs text-paper/60">clube do livro</span>
          </span>
        </a>
        <nav class="flex-1 space-y-1 px-3" aria-label="Navegação principal">
          @for (item of nav(); track item.path) {
            <a [routerLink]="item.path" routerLinkActive="!bg-amber-brand !text-white shadow-md shadow-black/20"
               class="flex items-center gap-3 rounded-xl px-3 py-2.5 text-sm font-medium text-paper/75 transition hover:bg-white/10 hover:text-paper">
              <app-icon [name]="item.icon" [size]="19" /> {{ item.label }}
            </a>
          }
        </nav>
        <div class="m-3 rounded-2xl bg-white/5 p-3">
          <a routerLink="/profile" class="flex items-center gap-3 rounded-xl p-1 hover:bg-white/5">
            <app-avatar [name]="user()?.name ?? ''" [url]="user()?.profileImageUrl" [size]="38" />
            <span class="min-w-0 flex-1">
              <span class="block truncate text-sm font-semibold">{{ user()?.name }}</span>
              <span class="block text-xs text-paper/55">{{ auth.isAdmin() ? 'Administrador' : 'Membro' }}</span>
            </span>
          </a>
          <div class="mt-2 flex gap-1">
            <button type="button" (click)="theme.toggle()" class="flex flex-1 items-center justify-center gap-2 rounded-lg py-2 text-xs text-paper/70 hover:bg-white/10"
                    [attr.aria-label]="theme.dark() ? 'Ativar modo claro' : 'Ativar modo escuro'">
              <app-icon [name]="theme.dark() ? 'sun' : 'moon'" [size]="16" /> {{ theme.dark() ? 'Claro' : 'Escuro' }}
            </button>
            <button type="button" (click)="auth.logout()" class="flex flex-1 items-center justify-center gap-2 rounded-lg py-2 text-xs text-paper/70 hover:bg-white/10">
              <app-icon name="logout" [size]="16" /> Sair
            </button>
          </div>
        </div>
      </aside>

      <!-- Topo (celular) -->
      <header class="sticky top-0 z-30 flex items-center justify-between border-b border-cocoa/10 bg-paper/85 px-4 py-3 backdrop-blur lg:hidden dark:border-graphite-line dark:bg-graphite/85">
        <a routerLink="/dashboard" class="flex items-center gap-2">
          <span class="flex h-8 w-8 items-center justify-center rounded-lg bg-amber-brand text-white"><app-icon name="book" [size]="18" /></span>
          <span class="font-serif text-xl font-semibold">ChoppBook</span>
        </a>
        <div class="flex items-center gap-1">
          <button type="button" class="btn-ghost !p-2" (click)="theme.toggle()" [attr.aria-label]="theme.dark() ? 'Ativar modo claro' : 'Ativar modo escuro'">
            <app-icon [name]="theme.dark() ? 'sun' : 'moon'" />
          </button>
          <a routerLink="/profile" aria-label="Meu perfil"><app-avatar [name]="user()?.name ?? ''" [url]="user()?.profileImageUrl" [size]="34" /></a>
        </div>
      </header>

      <main class="min-w-0 flex-1 px-4 pt-6 pb-28 sm:px-6 lg:px-10 lg:pt-10 lg:pb-12">
        <div class="mx-auto max-w-6xl"><router-outlet /></div>
      </main>

      <!-- Navegação inferior (celular) -->
      <nav class="fixed inset-x-0 bottom-0 z-30 grid border-t border-cocoa/10 bg-white/95 pb-[env(safe-area-inset-bottom)] backdrop-blur lg:hidden dark:border-graphite-line dark:bg-graphite-soft/95"
           [style.grid-template-columns]="'repeat(' + mobileNav().length + ', minmax(0, 1fr))'" aria-label="Navegação principal">
        @for (item of mobileNav(); track item.path) {
          <a [routerLink]="item.path" routerLinkActive="!text-amber-brand"
             class="flex flex-col items-center gap-0.5 py-2.5 text-[11px] font-medium text-cocoa/60 dark:text-paper/55">
            <app-icon [name]="item.icon" [size]="21" /> {{ item.short }}
          </a>
        }
      </nav>
    </div>
  `,
})
export class ShellComponent implements OnInit, OnDestroy {
  readonly auth = inject(AuthService);
  readonly theme = inject(ThemeService);
  private readonly api = inject(ApiService);
  private readonly realtime = inject(RealtimeService);

  readonly user = this.auth.user;

  readonly nav = computed<NavItem[]>(() => [
    { path: '/dashboard', label: 'Início', short: 'Início', icon: 'home' },
    { path: '/selections', label: 'Seleções', short: 'Seleções', icon: 'vote' },
    { path: '/bookshelf', label: 'Nossa estante', short: 'Estante', icon: 'library' },
    { path: '/statistics', label: 'Estatísticas', short: 'Números', icon: 'chart' },
    { path: '/members', label: 'Membros', short: 'Membros', icon: 'users' },
    { path: '/profile', label: 'Meu perfil', short: 'Perfil', icon: 'user' },
  ]);
  readonly mobileNav = computed(() => this.nav().filter((i) => i.path !== '/profile'));

  ngOnInit(): void {
    // Atualiza o perfil (permissões podem ter mudado) e conecta o tempo real.
    this.api.me().subscribe({ next: (u) => this.auth.updateUser(u), error: () => {} });
    void this.realtime.start();
  }

  ngOnDestroy(): void {
    void this.realtime.stop();
  }
}

/** Layout das telas públicas (login, cadastro, recuperação de senha). */
@Component({
  selector: 'app-auth-layout',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, IconComponent],
  template: `
    <div class="grid min-h-dvh lg:grid-cols-2">
      <section class="relative hidden overflow-hidden bg-cocoa p-12 text-paper lg:flex lg:flex-col lg:justify-between">
        <div class="flex items-center gap-3">
          <span class="flex h-11 w-11 items-center justify-center rounded-xl bg-amber-brand text-white"><app-icon name="book" [size]="24" /></span>
          <span class="font-serif text-3xl font-semibold">ChoppBook</span>
        </div>
        <div class="relative z-10 max-w-md">
          <h1 class="text-5xl font-semibold leading-[1.05]">Um livro por mês, escolhido por todos.</h1>
          <p class="mt-5 text-lg text-paper/70">Indique, vote e acompanhe a estante do seu clube do livro — com a democracia de uma boa conversa de bar.</p>
        </div>
        <!-- Estante decorativa -->
        <div class="relative z-10 flex items-end gap-1.5" aria-hidden="true">
          @for (b of spines; track $index) {
            <div class="rounded-t-sm shadow-lg" [style.height.px]="b.h" [style.width.px]="b.w" [style.background]="b.c"></div>
          }
        </div>
        <div class="absolute inset-x-12 bottom-10 h-3 rounded-sm bg-amber-deep/80"></div>
        <div class="absolute -top-24 -right-24 h-80 w-80 rounded-full bg-amber-brand/20 blur-3xl"></div>
      </section>
      <section class="flex items-center justify-center px-5 py-10">
        <div class="w-full max-w-sm animate-fade-up"><router-outlet /></div>
      </section>
    </div>
  `,
})
export class AuthLayoutComponent {
  readonly spines = [
    { h: 150, w: 30, c: '#D97706' }, { h: 170, w: 24, c: '#F5EBDD' }, { h: 130, w: 36, c: '#B45309' },
    { h: 180, w: 22, c: '#FBE3BF' }, { h: 140, w: 30, c: '#6B3F1D' }, { h: 160, w: 26, c: '#D97706' },
    { h: 120, w: 40, c: '#F5EBDD' }, { h: 175, w: 28, c: '#B45309' }, { h: 150, w: 22, c: '#FBE3BF' },
  ];
}
