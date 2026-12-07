import { BreakpointObserver, Breakpoints } from '@angular/cdk/layout';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatListModule } from '@angular/material/list';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../core/auth/auth.service';
import { Role } from '../core/models/api.models';
import { NotificationsMenuComponent } from './notifications-menu.component';

interface NavItem {
  label: string;
  icon: string;
  link: string;
}

const NAVIGATION: Record<Role, NavItem[]> = {
  Patient: [
    { label: 'Book appointment', icon: 'add_circle', link: '/patient/book' },
    { label: 'My appointments', icon: 'event_note', link: '/patient/appointments' },
  ],
  Doctor: [
    { label: 'Daily agenda', icon: 'today', link: '/doctor/agenda' },
    { label: 'My schedule', icon: 'schedule', link: '/doctor/schedule' },
  ],
  Admin: [
    { label: 'Dashboard', icon: 'insights', link: '/admin/dashboard' },
    { label: 'Appointments', icon: 'event', link: '/admin/appointments' },
    { label: 'Doctors', icon: 'medical_services', link: '/admin/doctors' },
    { label: 'Specialties', icon: 'category', link: '/admin/specialties' },
    { label: 'Audit log', icon: 'policy', link: '/admin/audit' },
  ],
};

@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatToolbarModule,
    MatSidenavModule,
    MatListModule,
    MatIconModule,
    MatButtonModule,
    MatTooltipModule,
    NotificationsMenuComponent,
  ],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShellComponent {
  protected readonly auth = inject(AuthService);
  protected readonly isHandset = toSignal(
    inject(BreakpointObserver)
      .observe(Breakpoints.Handset)
      .pipe(map((result) => result.matches)),
    { initialValue: false },
  );
  protected readonly navItems = computed(() => {
    const role = this.auth.role();
    return role ? NAVIGATION[role] : [];
  });
}
