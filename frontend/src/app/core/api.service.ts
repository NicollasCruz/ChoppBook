import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  Book,
  BookRankingEntry,
  BookReview,
  BookReviews,
  BookSearchResult,
  BookshelfEntry,
  ClubSettings,
  CreateSelectionRequest,
  Dashboard,
  MyNominations,
  MyVote,
  NominationItemRequest,
  NominationOption,
  SelectionDetail,
  SelectionResults,
  SelectionStatus,
  SelectionSummary,
  Statistics,
  User,
  UserRole,
  VoteEntry,
  VotingOption,
} from './models';

/** Cliente HTTP tipado da API do ChoppBook. */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  // Usuários e clube
  users(): Observable<User[]> {
    return this.http.get<User[]>('/api/users');
  }
  me(): Observable<User> {
    return this.http.get<User>('/api/users/me');
  }
  updateMe(body: { name: string; profileImageUrl: string | null }): Observable<User> {
    return this.http.put<User>('/api/users/me', body);
  }
  uploadAvatar(file: File): Observable<User> {
    const form = new FormData();
    form.append('file', file);
    return this.http.post<User>('/api/users/me/avatar', form);
  }
  changePassword(body: { currentPassword: string; newPassword: string }): Observable<void> {
    return this.http.put<void>('/api/users/me/password', body);
  }
  adminUpdateUser(id: string, body: { role: UserRole; isActive: boolean; canCreateSelections: boolean }): Observable<User> {
    return this.http.put<User>(`/api/users/${id}`, body);
  }
  settings(): Observable<ClubSettings> {
    return this.http.get<ClubSettings>('/api/settings');
  }
  updateSettings(body: ClubSettings): Observable<ClubSettings> {
    return this.http.put<ClubSettings>('/api/settings', body);
  }

  // Livros
  searchBooks(q: string): Observable<BookSearchResult[]> {
    return this.http.get<BookSearchResult[]>('/api/books/search', { params: { q } });
  }
  book(id: string): Observable<Book> {
    return this.http.get<Book>(`/api/books/${id}`);
  }

  // Avaliações e ranking dos livros lidos
  bookRanking(): Observable<BookRankingEntry[]> {
    return this.http.get<BookRankingEntry[]>('/api/books/ranking');
  }
  bookReviews(id: string): Observable<BookReviews> {
    return this.http.get<BookReviews>(`/api/books/${id}/reviews`);
  }
  submitReview(id: string, body: { rating: number; comment: string | null }): Observable<BookReview> {
    return this.http.put<BookReview>(`/api/books/${id}/reviews/me`, body);
  }
  deleteMyReview(id: string): Observable<void> {
    return this.http.delete<void>(`/api/books/${id}/reviews/me`);
  }
  deleteReview(id: string, reviewId: string): Observable<void> {
    return this.http.delete<void>(`/api/books/${id}/reviews/${reviewId}`);
  }

  // Seleções
  selections(status?: SelectionStatus): Observable<SelectionSummary[]> {
    const params = status ? new HttpParams().set('status', status) : undefined;
    return this.http.get<SelectionSummary[]>('/api/selections', { params });
  }
  selection(id: string): Observable<SelectionDetail> {
    return this.http.get<SelectionDetail>(`/api/selections/${id}`);
  }
  createSelection(body: CreateSelectionRequest): Observable<SelectionDetail> {
    return this.http.post<SelectionDetail>('/api/selections', body);
  }
  startVoting(id: string): Observable<SelectionDetail> {
    return this.http.post<SelectionDetail>(`/api/selections/${id}/start-voting`, {});
  }
  reopenNominations(id: string, nominationDeadline: string | null): Observable<SelectionDetail> {
    return this.http.post<SelectionDetail>(`/api/selections/${id}/reopen-nominations`, { nominationDeadline });
  }
  finish(id: string): Observable<SelectionResults> {
    return this.http.post<SelectionResults>(`/api/selections/${id}/finish`, {});
  }
  cancel(id: string): Observable<SelectionDetail> {
    return this.http.post<SelectionDetail>(`/api/selections/${id}/cancel`, {});
  }

  // Indicações
  nominations(id: string): Observable<NominationOption[]> {
    return this.http.get<NominationOption[]>(`/api/selections/${id}/nominations`);
  }
  myNominations(id: string): Observable<MyNominations> {
    return this.http.get<MyNominations>(`/api/selections/${id}/nominations/me`);
  }
  submitNominations(id: string, items: NominationItemRequest[]): Observable<MyNominations> {
    return this.http.put<MyNominations>(`/api/selections/${id}/nominations/me`, { items });
  }

  // Votação
  votingOptions(id: string): Observable<VotingOption[]> {
    return this.http.get<VotingOption[]>(`/api/selections/${id}/voting-options`);
  }
  myVote(id: string): Observable<MyVote> {
    return this.http.get<MyVote>(`/api/selections/${id}/votes/me`);
  }
  submitVote(id: string, votes: VoteEntry[]): Observable<MyVote> {
    return this.http.put<MyVote>(`/api/selections/${id}/votes/me`, { votes });
  }

  // Resultados, estante e estatísticas
  results(id: string): Observable<SelectionResults> {
    return this.http.get<SelectionResults>(`/api/selections/${id}/results`);
  }
  dashboard(): Observable<Dashboard> {
    return this.http.get<Dashboard>('/api/dashboard');
  }
  bookshelf(filters: { year?: number | null; author?: string; title?: string }): Observable<BookshelfEntry[]> {
    let params = new HttpParams();
    if (filters.year) params = params.set('year', filters.year);
    if (filters.author) params = params.set('author', filters.author);
    if (filters.title) params = params.set('title', filters.title);
    return this.http.get<BookshelfEntry[]>('/api/bookshelf', { params });
  }
  statistics(): Observable<Statistics> {
    return this.http.get<Statistics>('/api/statistics');
  }
}
