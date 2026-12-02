import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Exige usuário autenticado. */
export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  return auth.isAuthenticated()
    ? true
    : inject(Router).createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
};

/** Páginas de login/cadastro: redireciona quem já está autenticado. */
export const guestGuard: CanActivateFn = () =>
  inject(AuthService).isAuthenticated() ? inject(Router).createUrlTree(['/dashboard']) : true;

/** Exige perfil de administrador (a API também valida). */
export const adminGuard: CanActivateFn = () =>
  inject(AuthService).isAdmin() ? true : inject(Router).createUrlTree(['/dashboard']);

/** Exige permissão para criar seleções (a API também valida). */
export const canCreateSelectionGuard: CanActivateFn = () =>
  inject(AuthService).user()?.mayCreateSelections ? true : inject(Router).createUrlTree(['/selections']);
