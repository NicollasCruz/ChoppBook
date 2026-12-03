// Tipos espelhando os DTOs da API (ChoppBook.Application/Dtos).

export type UserRole = 'Member' | 'Admin';

export type SelectionStatus =
  | 'AwaitingNominations'
  | 'NominationsCompleted'
  | 'VotingOpen'
  | 'VotingCompleted'
  | 'Finished'
  | 'Cancelled';

export type SelectionAction =
  | 'nominate'
  | 'vote'
  | 'startVoting'
  | 'reopenNominations'
  | 'finish'
  | 'cancel'
  | 'viewOptions'
  | 'viewResults';

export interface User {
  id: string;
  name: string;
  email: string;
  profileImageUrl: string | null;
  role: UserRole;
  isActive: boolean;
  canCreateSelections: boolean;
  mayCreateSelections: boolean;
  createdAt: string;
}

export interface UserSummary {
  id: string;
  name: string;
  profileImageUrl: string | null;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  user: User;
}

export interface ClubSettings {
  clubName: string;
  defaultMinPages: number;
  defaultMaxPages: number;
  membersCanCreateSelections: boolean;
}

export interface Book {
  id: string;
  title: string;
  author: string;
  isbn: string | null;
  pageCount: number;
  coverImageUrl: string | null;
  synopsis: string | null;
}

export interface BookSearchResult {
  source: 'catalog' | 'google' | 'openlibrary';
  bookId: string | null;
  externalId: string | null;
  title: string;
  author: string;
  isbn: string | null;
  pageCount: number | null;
  coverImageUrl: string | null;
  synopsis: string | null;
}

export interface SelectionProgress {
  participants: number;
  nominated: number;
  voted: number;
}

export interface SelectionSummary {
  id: string;
  title: string;
  referenceMonth: number;
  referenceYear: number;
  status: SelectionStatus;
  createdBy: UserSummary;
  createdAt: string;
  finishedAt: string | null;
  progress: SelectionProgress;
  winnerBook: Book | null;
}

export interface ParticipantStatus {
  userId: string;
  name: string;
  profileImageUrl: string | null;
  hasNominated: boolean;
  hasVoted: boolean;
}

export interface SelectionViewer {
  isParticipant: boolean;
  hasNominated: boolean;
  hasVoted: boolean;
  canManage: boolean;
  availableActions: SelectionAction[];
  participantsWithoutEnoughOptions: string[];
}

export interface SelectionDetail {
  id: string;
  title: string;
  referenceMonth: number;
  referenceYear: number;
  status: SelectionStatus;
  minPages: number;
  maxPages: number;
  notes: string | null;
  createdBy: UserSummary;
  createdAt: string;
  nominationDeadline: string | null;
  votingDeadline: string | null;
  votingStartedAt: string | null;
  finishedAt: string | null;
  cancelledAt: string | null;
  winnerBook: Book | null;
  progress: SelectionProgress;
  participants: ParticipantStatus[];
  viewer: SelectionViewer;
}

export interface CreateSelectionRequest {
  title: string;
  referenceMonth: number;
  referenceYear: number;
  participantIds: string[];
  minPages: number | null;
  maxPages: number | null;
  nominationDeadline: string | null;
  votingDeadline: string | null;
  notes: string | null;
}

export interface NominationItemRequest {
  bookId: string | null;
  title: string | null;
  author: string | null;
  pageCount: number | null;
  isbn: string | null;
  coverImageUrl: string | null;
  synopsis: string | null;
  justification: string | null;
}

export interface MyNomination {
  book: Book;
  justification: string | null;
}

export interface MyNominations {
  items: MyNomination[];
  submittedAt: string | null;
  minPages: number;
  maxPages: number;
  canEdit: boolean;
}

export interface NominationOption {
  book: Book;
  justifications: string[];
  nominationCount: number;
  nominatedByMe: boolean;
  nominators: UserSummary[] | null;
}

export interface VotingOption {
  book: Book;
  justifications: string[];
  isEligible: boolean;
}

export interface VoteEntry {
  bookId: string;
  position: number;
}

export interface MyVote {
  votes: VoteEntry[];
  submittedAt: string | null;
  canEdit: boolean;
}

export interface RankingEntry {
  position: number;
  book: Book;
  firstPlaceVotes: number;
  secondPlaceVotes: number;
  thirdPlaceVotes: number;
  totalPoints: number;
  pointsPercentage: number;
  isWinner: boolean;
  decidedByDraw: boolean;
  nominators: UserSummary[];
}

export interface SelectionResults {
  selectionId: string;
  title: string;
  referenceMonth: number;
  referenceYear: number;
  finishedAt: string;
  ballotsCount: number;
  totalPoints: number;
  tieBrokenByDraw: boolean;
  winner: RankingEntry;
  ranking: RankingEntry[];
}

export interface BookshelfEntry {
  selectionId: string;
  selectionTitle: string;
  referenceMonth: number;
  referenceYear: number;
  book: Book;
  totalPoints: number;
  nominators: UserSummary[];
  finishedAt: string;
  averageRating: number | null;
  reviewCount: number;
}

// ---------------------------------------------------------------- Avaliações

export interface RatingSummary {
  average: number | null;
  count: number;
  /** Quantidade de avaliações com 1, 2, 3, 4 e 5 estrelas (nesta ordem). */
  distribution: number[];
}

export interface BookReview {
  id: string;
  user: UserSummary;
  rating: number;
  comment: string | null;
  createdAt: string;
  updatedAt: string;
  canDelete: boolean;
}

export interface BookReading {
  selectionId: string;
  selectionTitle: string;
  referenceMonth: number;
  referenceYear: number;
}

export interface BookReviews {
  book: Book;
  readings: BookReading[];
  summary: RatingSummary;
  rankingPosition: number | null;
  rankedBooks: number;
  canReview: boolean;
  myReview: BookReview | null;
  reviews: BookReview[];
}

export interface BookRankingEntry {
  position: number | null;
  book: Book;
  averageRating: number | null;
  reviewCount: number;
  myRating: number | null;
  lastReadMonth: number;
  lastReadYear: number;
}

export interface PendingAction {
  type: 'nominate' | 'vote' | 'startVoting' | 'finish';
  message: string;
  selectionId: string;
  route: string;
}

export interface Dashboard {
  userName: string;
  currentBook: BookshelfEntry | null;
  activeSelection: SelectionDetail | null;
  pendingActions: PendingAction[];
  recentReads: BookshelfEntry[];
  canCreateSelection: boolean;
}

export interface NamedCount {
  id: string | null;
  name: string;
  count: number;
}

export interface MemberParticipation {
  userId: string;
  name: string;
  profileImageUrl: string | null;
  selections: number;
  nominated: number;
  voted: number;
  participationRate: number;
}

export interface Statistics {
  totalSelectedBooks: number;
  totalPages: number;
  averagePages: number;
  totalNominations: number;
  totalVotes: number;
  finishedSelections: number;
  topWinningNominators: NamedCount[];
  topAuthors: NamedCount[];
  participation: MemberParticipation[];
  pagesByBook: BookshelfEntry[];
}

export interface ApiProblem {
  title?: string;
  status?: number;
  code?: string;
  errors?: Record<string, string[]>;
}
