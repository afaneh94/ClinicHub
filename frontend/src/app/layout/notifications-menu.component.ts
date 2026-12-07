import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatBadgeModule } from '@angular/material/badge';
import { MatButtonModule } from '@angular/material/button';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatTooltipModule } from '@angular/material/tooltip';
import { interval } from 'rxjs';
import { ClinicApi } from '../core/api/clinic-api.service';
import { parseUtc } from '../shared/date-utils';

/** Refresh interval for the unread badge. Notifications are produced asynchronously by the outbox. */
const POLL_INTERVAL_MS = 60_000;

/** Toolbar bell showing in-app notifications (booking confirmations, reminders, waitlist openings). */
@Component({
  selector: 'app-notifications-menu',
  imports: [DatePipe, MatBadgeModule, MatButtonModule, MatDividerModule, MatIconModule, MatMenuModule, MatTooltipModule],
  template: `
    <button
      mat-icon-button
      [matMenuTriggerFor]="menu"
      (menuOpened)="notifications.reload()"
      matTooltip="Notifications"
      [attr.aria-label]="'Notifications, ' + unread() + ' unread'"
    >
      <mat-icon [matBadge]="unread() || null" matBadgeColor="warn" matBadgeSize="small" aria-hidden="false">notifications</mat-icon>
    </button>
    <mat-menu #menu="matMenu" xPosition="before" class="notifications-panel">
      <div class="header" (click)="$event.stopPropagation()" (keydown)="$event.stopPropagation()" tabindex="-1">
        <span>Notifications</span>
        <button mat-button type="button" [disabled]="!unread()" (click)="markAllRead()">Mark all read</button>
      </div>
      <mat-divider />
      @for (n of notifications.value()?.items ?? []; track n.id) {
        <div class="item" [class.unread]="!n.isRead">
          <div class="title">{{ n.title }}</div>
          <div class="message">{{ n.message }}</div>
          <div class="time">{{ toLocal(n.createdAtUtc) | date: 'd MMM, HH:mm' }}</div>
        </div>
      } @empty {
        <div class="empty">You're all caught up.</div>
      }
    </mat-menu>
  `,
  styles: `
    .header { display: flex; align-items: center; justify-content: space-between; padding: 4px 8px 4px 16px; font-weight: 500; }
    .item { padding: 10px 16px; max-width: 360px; border-left: 3px solid transparent; }
    .item.unread { border-left-color: var(--mat-sys-primary); background: var(--mat-sys-surface-container-low); }
    .title { font-weight: 500; }
    .message { font-size: 13px; color: var(--mat-sys-on-surface-variant); }
    .time { font-size: 11px; color: var(--mat-sys-outline); margin-top: 2px; }
    .empty { padding: 16px; color: var(--mat-sys-on-surface-variant); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotificationsMenuComponent implements OnInit {
  private readonly api = inject(ClinicApi);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly notifications = rxResource({ loader: () => this.api.getNotifications() });
  protected readonly toLocal = parseUtc;

  ngOnInit(): void {
    interval(POLL_INTERVAL_MS)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.notifications.reload());
  }

  protected unread(): number {
    return this.notifications.value()?.unreadCount ?? 0;
  }

  markAllRead(): void {
    this.api.markAllNotificationsRead().subscribe(() => this.notifications.reload());
  }
}
