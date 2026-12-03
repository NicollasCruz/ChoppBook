import { Routes } from '@angular/router';
import { authGuard, canCreateSelectionGuard, guestGuard } from './core/guards';
import { AuthLayoutComponent, ShellComponent } from './layout/shell.component';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  {
    path: '',
    component: AuthLayoutComponent,
    canActivate: [guestGuard],
    children: [
      { path: 'login', title: 'Entrar · ChoppBook', loadComponent: () => import('./pages/auth/auth.pages').then((m) => m.LoginPage) },
      { path: 'register', title: 'Criar conta · ChoppBook', loadComponent: () => import('./pages/auth/auth.pages').then((m) => m.RegisterPage) },
      { path: 'forgot-password', title: 'Recuperar senha · ChoppBook', loadComponent: () => import('./pages/auth/auth.pages').then((m) => m.ForgotPasswordPage) },
      { path: 'reset-password', title: 'Nova senha · ChoppBook', loadComponent: () => import('./pages/auth/auth.pages').then((m) => m.ResetPasswordPage) },
    ],
  },
  {
    path: '',
    component: ShellComponent,
    canActivate: [authGuard],
    children: [
      { path: 'dashboard', title: 'Início · ChoppBook', loadComponent: () => import('./pages/dashboard/dashboard.page').then((m) => m.DashboardPage) },
      { path: 'selections', title: 'Seleções · ChoppBook', loadComponent: () => import('./pages/selections/selections-list.page').then((m) => m.SelectionsListPage) },
      {
        path: 'selections/new',
        title: 'Nova seleção · ChoppBook',
        canActivate: [canCreateSelectionGuard],
        loadComponent: () => import('./pages/selections/selection-new.page').then((m) => m.SelectionNewPage),
      },
      { path: 'selections/:id', title: 'Seleção · ChoppBook', loadComponent: () => import('./pages/selections/selection-detail.page').then((m) => m.SelectionDetailPage) },
      { path: 'selections/:id/nominate', title: 'Indicar livros · ChoppBook', loadComponent: () => import('./pages/selections/nominate.page').then((m) => m.NominatePage) },
      { path: 'selections/:id/vote', title: 'Votar · ChoppBook', loadComponent: () => import('./pages/selections/vote.page').then((m) => m.VotePage) },
      { path: 'selections/:id/results', title: 'Resultado · ChoppBook', loadComponent: () => import('./pages/selections/results.page').then((m) => m.ResultsPage) },
      { path: 'bookshelf', title: 'Nossa estante · ChoppBook', loadComponent: () => import('./pages/bookshelf/bookshelf.page').then((m) => m.BookshelfPage) },
      { path: 'books/:id', title: 'Livro · ChoppBook', loadComponent: () => import('./pages/books/book.page').then((m) => m.BookPage) },
      { path: 'statistics', title: 'Estatísticas · ChoppBook', loadComponent: () => import('./pages/statistics/statistics.page').then((m) => m.StatisticsPage) },
      { path: 'members', title: 'Membros · ChoppBook', loadComponent: () => import('./pages/members/members.page').then((m) => m.MembersPage) },
      { path: 'profile', title: 'Meu perfil · ChoppBook', loadComponent: () => import('./pages/profile/profile.page').then((m) => m.ProfilePage) },
    ],
  },
  { path: '**', redirectTo: 'dashboard' },
];
