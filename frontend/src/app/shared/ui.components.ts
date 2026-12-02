import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { STATUS_LABELS, initials } from '../core/format';
import { SelectionStatus } from '../core/models';
import { IconComponent } from './icon.component';

const COVER_PALETTES = [
  ['#422006', '#D97706'],
  ['#7C2D12', '#F5EBDD'],
  ['#18181B', '#D97706'],
  ['#14532D', '#F5EBDD'],
  ['#1E3A5F', '#FBE3BF'],
  ['#6B3F1D', '#FBE3BF'],
  ['#4C1D95', '#F5EBDD'],
];

/** Capa do livro; sem imagem (ou se ela falhar), gera uma capa tipográfica. */
@Component({
  selector: 'app-book-cover',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <div
      class="relative overflow-hidden rounded-md shadow-md shadow-cocoa/20 ring-1 ring-black/5 transition-transform duration-300"
      [class]="hover() ? 'hover:-translate-y-1' : ''"
      [style.aspect-ratio]="'2 / 3'"
    >
      @if (url() && !failed()) {
        <img [src]="url()" [alt]="'Capa de ' + title()" class="h-full w-full object-cover" loading="lazy"
             (error)="failed.set(true)" />
      } @else {
        <div class="flex h-full w-full flex-col justify-between p-[9%]" [style.background]="palette()[0]" [style.color]="palette()[1]">
          <div class="h-[3%] w-1/3 rounded-full opacity-60" [style.background]="palette()[1]"></div>
          <div>
            <p class="font-serif font-semibold leading-tight [overflow-wrap:anywhere]"
               [style.font-size]="titleSize()">{{ title() }}</p>
            <p class="mt-1 opacity-75" [style.font-size]="authorSize()">{{ author() }}</p>
          </div>
          <div class="h-[3%] w-full rounded-full opacity-30" [style.background]="palette()[1]"></div>
        </div>
      }
      <!-- lombada -->
      <div class="pointer-events-none absolute inset-y-0 left-0 w-[6%] bg-linear-to-r from-black/25 to-transparent"></div>
    </div>
  `,
})
export class BookCoverComponent {
  readonly url = input<string | null | undefined>(null);
  readonly title = input('');
  readonly author = input('');
  readonly width = input(120);
  readonly hover = input(false);
  readonly failed = signal(false);

  readonly palette = computed(() => {
    let hash = 0;
    for (const c of this.title()) hash = (hash * 31 + c.charCodeAt(0)) | 0;
    return COVER_PALETTES[Math.abs(hash) % COVER_PALETTES.length];
  });
  readonly titleSize = computed(() => `${Math.max(9, this.width() / 9)}px`);
  readonly authorSize = computed(() => `${Math.max(7, this.width() / 14)}px`);
}

@Component({
  selector: 'app-avatar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'inline-flex shrink-0' },
  template: `
    @if (url() && !failed()) {
      <img [src]="url()" [alt]="name()" [style.width.px]="size()" [style.height.px]="size()"
           class="rounded-full object-cover ring-2 ring-white dark:ring-graphite-soft" (error)="failed.set(true)" />
    } @else {
      <span [style.width.px]="size()" [style.height.px]="size()" [style.font-size.px]="size() * 0.38"
            [title]="name()"
            class="flex items-center justify-center rounded-full bg-amber-soft font-semibold text-cocoa ring-2 ring-white dark:bg-cocoa-soft dark:text-paper dark:ring-graphite-soft">
        {{ letters() }}
      </span>
    }
  `,
})
export class AvatarComponent {
  readonly name = input('');
  readonly url = input<string | null | undefined>(null);
  readonly size = input(36);
  readonly failed = signal(false);
  readonly letters = computed(() => initials(this.name()));
}

@Component({
  selector: 'app-status-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="chip" [class]="classes()">
    <span class="h-1.5 w-1.5 rounded-full bg-current"></span>{{ label() }}
  </span>`,
})
export class StatusBadgeComponent {
  readonly status = input.required<SelectionStatus>();
  readonly label = computed(() => STATUS_LABELS[this.status()]);
  readonly classes = computed(() => {
    switch (this.status()) {
      case 'AwaitingNominations':
        return 'bg-sky-100 text-sky-800 dark:bg-sky-900/40 dark:text-sky-200';
      case 'NominationsCompleted':
        return 'bg-indigo-100 text-indigo-800 dark:bg-indigo-900/40 dark:text-indigo-200';
      case 'VotingOpen':
        return 'bg-amber-soft text-amber-deep dark:bg-amber-brand/20 dark:text-amber-soft';
      case 'VotingCompleted':
        return 'bg-orange-100 text-orange-800 dark:bg-orange-900/40 dark:text-orange-200';
      case 'Finished':
        return 'bg-emerald-100 text-emerald-800 dark:bg-emerald-900/40 dark:text-emerald-200';
      default:
        return 'bg-zinc-200 text-zinc-700 dark:bg-zinc-700/50 dark:text-zinc-300';
    }
  });
}

@Component({
  selector: 'app-progress-bar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex items-center justify-between text-sm">
      <span class="font-medium">{{ label() }}</span>
      <span class="muted tabular-nums">{{ value() }} de {{ total() }}</span>
    </div>
    <div class="mt-1.5 h-2.5 overflow-hidden rounded-full bg-cocoa/10 dark:bg-white/10" role="progressbar"
         [attr.aria-valuenow]="value()" [attr.aria-valuemax]="total()" [attr.aria-label]="label()">
      <div class="h-full rounded-full bg-linear-to-r from-amber-brand to-amber-deep transition-[width] duration-700 ease-out"
           [style.width.%]="pct()"></div>
    </div>
  `,
})
export class ProgressBarComponent {
  readonly label = input('');
  readonly value = input(0);
  readonly total = input(0);
  readonly pct = computed(() => (this.total() ? (this.value() / this.total()) * 100 : 0));
}

@Component({
  selector: 'app-skeleton',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    @switch (variant()) {
      @case ('cards') {
        <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          @for (i of rows(); track i) {
            <div class="card flex gap-4 p-4">
              <div class="skeleton h-28 w-20 shrink-0"></div>
              <div class="flex-1 space-y-3 py-1">
                <div class="skeleton h-4 w-3/4"></div>
                <div class="skeleton h-3 w-1/2"></div>
                <div class="skeleton h-3 w-2/3"></div>
              </div>
            </div>
          }
        </div>
      }
      @case ('page') {
        <div class="space-y-6">
          <div class="skeleton h-9 w-64"></div>
          <div class="card space-y-4 p-6">
            <div class="skeleton h-5 w-1/3"></div>
            <div class="skeleton h-3 w-full"></div>
            <div class="skeleton h-3 w-5/6"></div>
          </div>
          <div class="grid gap-4 sm:grid-cols-3">
            @for (i of rows(); track i) { <div class="skeleton h-28"></div> }
          </div>
        </div>
      }
      @default {
        <div class="space-y-3">
          @for (i of rows(); track i) { <div class="skeleton h-12 w-full"></div> }
        </div>
      }
    }
  `,
})
export class SkeletonComponent {
  readonly variant = input<'cards' | 'page' | 'list'>('list');
  readonly count = input(3);
  readonly rows = computed(() => Array.from({ length: this.count() }, (_, i) => i));
}

@Component({
  selector: 'app-empty-state',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    <div class="card flex flex-col items-center px-6 py-12 text-center animate-fade-up">
      <div class="mb-4 flex h-14 w-14 items-center justify-center rounded-2xl bg-amber-soft text-amber-deep dark:bg-amber-brand/15 dark:text-amber-soft">
        <app-icon [name]="icon()" [size]="28" />
      </div>
      <h3 class="text-lg font-semibold">{{ title() }}</h3>
      <p class="muted mt-1 max-w-md text-sm">{{ message() }}</p>
      <div class="mt-5"><ng-content /></div>
    </div>
  `,
})
export class EmptyStateComponent {
  readonly icon = input('books');
  readonly title = input('');
  readonly message = input('');
}

@Component({
  selector: 'app-page-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent, RouterLink],
  template: `
    <header class="mb-6 flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between animate-fade-up">
      <div>
        @if (backLink()) {
          <a [routerLink]="backLink()" class="muted mb-2 inline-flex items-center gap-1 text-sm hover:text-amber-brand">
            <app-icon name="arrow-left" [size]="16" /> {{ backLabel() }}
          </a>
        }
        @if (eyebrow()) {
          <p class="text-xs font-semibold uppercase tracking-[0.18em] text-amber-brand">{{ eyebrow() }}</p>
        }
        <h1 class="text-3xl font-semibold sm:text-4xl">{{ title() }}</h1>
        @if (subtitle()) { <p class="muted mt-1.5">{{ subtitle() }}</p> }
      </div>
      <div class="flex flex-wrap gap-2"><ng-content /></div>
    </header>
  `,
})
export class PageHeaderComponent {
  readonly title = input('');
  readonly subtitle = input<string | null>(null);
  readonly eyebrow = input<string | null>(null);
  readonly backLink = input<string | null>(null);
  readonly backLabel = input('Voltar');
}
