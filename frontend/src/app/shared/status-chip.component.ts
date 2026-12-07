import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { AppointmentStatus } from '../core/models/api.models';

const LABELS: Record<AppointmentStatus, string> = {
  Scheduled: 'Scheduled',
  Completed: 'Completed',
  Cancelled: 'Cancelled',
  NoShow: 'No-show',
};

/** Status badge: always icon + text, never color alone. */
@Component({
  selector: 'app-status-chip',
  template: `<span class="chip" [class]="'chip ' + status().toLowerCase()">
    <span class="material-icons" aria-hidden="true">{{ icon() }}</span>{{ label() }}
  </span>`,
  styles: `
    .chip { display: inline-flex; align-items: center; gap: 4px; padding: 2px 10px 2px 6px; border-radius: 12px;
            font-size: 12px; font-weight: 500; line-height: 20px; white-space: nowrap; }
    .material-icons { font-size: 16px; }
    .scheduled { background: #e3effc; color: #0f4a96; }
    .completed { background: #e3f4e6; color: #0b5d17; }
    .cancelled { background: #eeeeee; color: #555; }
    .noshow { background: #fde7e7; color: #a02525; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatusChipComponent {
  readonly status = input.required<AppointmentStatus>();
  readonly label = computed(() => LABELS[this.status()]);
  readonly icon = computed(
    () => ({ Scheduled: 'event', Completed: 'check_circle', Cancelled: 'block', NoShow: 'person_off' })[this.status()],
  );
}
