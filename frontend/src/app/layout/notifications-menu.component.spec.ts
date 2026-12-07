import { ComponentFixture, discardPeriodicTasks, fakeAsync, TestBed, tick } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of } from 'rxjs';
import { ClinicApi } from '../core/api/clinic-api.service';
import { NotificationsResponse } from '../core/models/api.models';
import { NotificationsMenuComponent } from './notifications-menu.component';

describe('NotificationsMenuComponent', () => {
  const unread: NotificationsResponse = {
    unreadCount: 2,
    items: [
      { id: 2, title: 'A slot opened up', message: 'Dr. Sami Khalil has a free slot on Tue 8 Dec.', createdAtUtc: '2026-12-07T08:00:00', isRead: false },
      { id: 1, title: 'Appointment confirmed', message: 'Tue 8 Dec at 09:00 with Dr. Sami Khalil.', createdAtUtc: '2026-12-06T08:00:00', isRead: false },
    ],
  };

  let fixture: ComponentFixture<NotificationsMenuComponent>;
  let api: jasmine.SpyObj<ClinicApi>;

  beforeEach(() => {
    api = jasmine.createSpyObj<ClinicApi>('ClinicApi', ['getNotifications', 'markAllNotificationsRead']);
    api.getNotifications.and.returnValue(of(unread));
    TestBed.configureTestingModule({
      imports: [NotificationsMenuComponent],
      providers: [provideNoopAnimations(), { provide: ClinicApi, useValue: api }],
    });
  });

  /** Creates the component inside fakeAsync so the polling interval can be controlled. */
  /** Runs change detection until the resource has loaded (resources resolve asynchronously). */
  function settle(): void {
    fixture.detectChanges();
    tick();
    fixture.detectChanges();
  }

  function render(): void {
    fixture = TestBed.createComponent(NotificationsMenuComponent);
    settle();
  }

  const trigger = () => (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('button')!;
  const panel = () => document.querySelector<HTMLElement>('.notifications-panel');

  it('shows the unread count on the bell', fakeAsync(() => {
    render();

    expect(trigger().getAttribute('aria-label')).toBe('Notifications, 2 unread');
    expect((fixture.nativeElement as HTMLElement).querySelector('.mat-badge-content')?.textContent?.trim()).toBe('2');
    discardPeriodicTasks();
  }));

  it('polls for new notifications every minute', fakeAsync(() => {
    render();
    const calls = api.getNotifications.calls.count();

    tick(60_000);
    settle();

    expect(api.getNotifications.calls.count()).toBe(calls + 1);
    discardPeriodicTasks();
  }));

  it('lists notifications and marks them all read', fakeAsync(() => {
    render();
    trigger().click();
    settle();

    expect(panel()?.textContent).toContain('A slot opened up');
    expect(panel()?.querySelectorAll('.item.unread').length).toBe(2);

    api.markAllNotificationsRead.and.returnValue(of(null));
    api.getNotifications.and.returnValue(of({ unreadCount: 0, items: unread.items.map((n) => ({ ...n, isRead: true })) }));
    Array.from(panel()?.querySelectorAll<HTMLButtonElement>('button') ?? [])
      .find((b) => b.textContent?.includes('Mark all read'))
      ?.click();
    settle();

    expect(api.markAllNotificationsRead).toHaveBeenCalled();
    expect(trigger().getAttribute('aria-label')).toBe('Notifications, 0 unread');
    discardPeriodicTasks();
  }));
});
