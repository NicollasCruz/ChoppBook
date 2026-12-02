import { SelectionStatus } from './models';

export const MONTHS = [
  'Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
  'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro',
];

export const monthYear = (month: number, year: number) => `${MONTHS[month - 1]} de ${year}`;

export const STATUS_LABELS: Record<SelectionStatus, string> = {
  AwaitingNominations: 'Aguardando indicações',
  NominationsCompleted: 'Indicações concluídas',
  VotingOpen: 'Votação aberta',
  VotingCompleted: 'Votação concluída',
  Finished: 'Finalizada',
  Cancelled: 'Cancelada',
};

/** Etapas exibidas no indicador de progresso da seleção (na ordem obrigatória). */
export const STATUS_STEPS: SelectionStatus[] = [
  'AwaitingNominations',
  'NominationsCompleted',
  'VotingOpen',
  'VotingCompleted',
  'Finished',
];

const dateTime = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short' });
const dateOnly = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'long' });

export const formatDateTime = (iso: string | null | undefined) => (iso ? dateTime.format(new Date(iso)) : '');
export const formatDate = (iso: string | null | undefined) => (iso ? dateOnly.format(new Date(iso)) : '');

export function greeting(date = new Date()): string {
  const h = date.getHours();
  if (h < 12) return 'Bom dia';
  if (h < 18) return 'Boa tarde';
  return 'Boa noite';
}

export const initials = (name: string) =>
  name
    .split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((p) => p[0]!.toUpperCase())
    .join('');

export const percent = (part: number, total: number) => (total === 0 ? 0 : Math.round((part / total) * 100));

/** Converte o valor de um <input type="datetime-local"> para ISO (UTC). */
export const localInputToIso = (value: string | null | undefined) => (value ? new Date(value).toISOString() : null);
