import { DatePipe, DecimalPipe, PercentPipe, TitleCasePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCardModule } from '@angular/material/card';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { ClinicApi } from '../../../core/api/clinic-api.service';
import { toIsoDate } from '../../../shared/date-utils';
import { DailyChartComponent } from './daily-chart.component';

@Component({
  selector: 'app-dashboard',
  imports: [
    DatePipe,
    DecimalPipe,
    PercentPipe,
    TitleCasePipe,
    ReactiveFormsModule,
    MatCardModule,
    MatIconModule,
    MatButtonModule,
    MatButtonToggleModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatProgressBarModule,
    MatTableModule,
    DailyChartComponent,
  ],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DashboardComponent {
  private readonly api = inject(ClinicApi);

  protected readonly range = inject(FormBuilder).group({
    from: [null as Date | null],
    to: [null as Date | null],
  });
  private readonly period = signal<{ from: string | null; to: string | null }>({ from: null, to: null });
  protected readonly view = signal<'chart' | 'table'>('chart');

  protected readonly stats = rxResource({
    request: () => this.period(),
    loader: ({ request }) => this.api.getDashboardStats(request.from, request.to),
  });

  protected readonly maxDoctorLoad = computed(() =>
    Math.max(1, ...(this.stats.value()?.busiestDoctors ?? []).map((d) => d.appointments)),
  );

  protected readonly dayColumns = ['day', 'scheduled', 'completed', 'cancelled', 'noShow', 'total'];

  applyRange(): void {
    const { from, to } = this.range.getRawValue();
    if (from && to) {
      this.period.set({ from: toIsoDate(from), to: toIsoDate(to) });
    }
  }

  resetRange(): void {
    this.range.reset();
    this.period.set({ from: null, to: null });
  }
}
