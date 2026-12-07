import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { DashboardStats } from '../../../core/models/api.models';

type Day = DashboardStats['perDay'][number];
type SeriesKey = 'scheduled' | 'completed' | 'cancelled' | 'noShow';

/**
 * Stacked bar chart of appointments per day, built with plain HTML/CSS (no chart library).
 * Series colors are a fixed categorical order validated for colour-vision deficiency;
 * identity is never colour-alone: legend + tooltip + table view.
 */
export const SERIES: ReadonlyArray<{ key: SeriesKey; label: string; color: string }> = [
  { key: 'scheduled', label: 'Scheduled', color: '#257de0' },
  { key: 'completed', label: 'Completed', color: '#f47230' },
  { key: 'cancelled', label: 'Cancelled', color: '#00b894' },
  { key: 'noShow', label: 'No-show', color: '#f2a600' },
];

@Component({
  selector: 'app-daily-chart',
  imports: [DatePipe],
  template: `
    <div class="legend" aria-hidden="true">
      @for (s of series; track s.key) {
        <span class="legend-item"><span class="swatch" [style.background]="s.color"></span>{{ s.label }}</span>
      }
    </div>

    <div class="chart" role="img" [attr.aria-label]="'Appointments per day, maximum ' + max() + ' per day'">
      <div class="y-axis">
        <span>{{ max() }}</span><span>{{ half() }}</span><span>0</span>
      </div>
      <div class="plot" (mouseleave)="hovered.set(null)">
        <div class="gridline" style="top: 0"></div>
        <div class="gridline" style="top: 50%"></div>
        @for (day of days(); track day.day; let i = $index) {
          <div class="column" (mouseenter)="hovered.set(i)" [class.dim]="hovered() !== null && hovered() !== i">
            <div class="stack" [style.height.%]="(day.total / max()) * 100">
              @for (s of series; track s.key) {
                @if (day[s.key] > 0) {
                  <div class="segment" [style.flex-grow]="day[s.key]" [style.background]="s.color"></div>
                }
              }
            </div>
            @if (i % labelEvery() === 0) {
              <span class="x-label">{{ day.day | date: 'd MMM' }}</span>
            }
          </div>
        }
        @if (hovered() !== null) {
          @let d = days()[hovered()!];
          <div class="tooltip" [style.left.%]="((hovered()! + 0.5) / days().length) * 100">
            <strong>{{ d.day | date: 'EEE d MMM' }}</strong>
            @for (s of series; track s.key) {
              <div class="tooltip-row"><span class="swatch" [style.background]="s.color"></span>{{ s.label }}<b>{{ d[s.key] }}</b></div>
            }
            <div class="tooltip-row total">Total<b>{{ d.total }}</b></div>
          </div>
        }
      </div>
    </div>
  `,
  styles: `
    :host { display: block; }
    .legend { display: flex; gap: 16px; flex-wrap: wrap; margin-bottom: 12px; font-size: 13px; color: #191919; }
    .legend-item { display: inline-flex; align-items: center; gap: 6px; }
    .swatch { width: 10px; height: 10px; border-radius: 2px; display: inline-block; }
    .chart { display: flex; gap: 8px; height: 240px; }
    .y-axis { display: flex; flex-direction: column; justify-content: space-between; font-size: 11px; color: #666;
              padding-bottom: 20px; text-align: right; min-width: 20px; font-variant-numeric: tabular-nums; }
    .plot { position: relative; flex: 1; display: flex; align-items: flex-end; gap: 2px; padding-bottom: 20px;
            border-bottom: 1px solid #d0d0d0; }
    .gridline { position: absolute; left: 0; right: 0; border-top: 1px dashed #e4e4e4; }
    .column { position: relative; flex: 1; height: 100%; display: flex; flex-direction: column; justify-content: flex-end;
              align-items: center; cursor: default; transition: opacity 120ms; }
    .column.dim { opacity: 0.45; }
    .stack { width: 70%; max-width: 28px; display: flex; flex-direction: column-reverse; gap: 2px; min-height: 0; }
    .segment { min-height: 2px; flex-basis: 0; }
    .stack .segment:last-child { border-radius: 4px 4px 0 0; }
    .x-label { position: absolute; bottom: -20px; font-size: 11px; color: #666; white-space: nowrap; }
    .tooltip { position: absolute; top: 0; transform: translateX(-50%); background: #fff; border: 1px solid #d0d0d0;
               border-radius: 8px; box-shadow: 0 2px 8px rgb(0 0 0 / 12%); padding: 8px 12px; font-size: 12px;
               color: #191919; pointer-events: none; min-width: 140px; z-index: 1; }
    .tooltip-row { display: flex; align-items: center; gap: 6px; margin-top: 4px; }
    .tooltip-row b { margin-left: auto; font-variant-numeric: tabular-nums; }
    .tooltip-row.total { border-top: 1px solid #eee; padding-top: 4px; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DailyChartComponent {
  readonly days = input.required<Day[]>();

  protected readonly series = SERIES;
  protected readonly hovered = signal<number | null>(null);
  protected readonly max = computed(() => {
    const top = Math.max(1, ...this.days().map((d) => d.total));
    return Math.ceil(top / 2) * 2; // even number so the midline label is whole
  });
  protected readonly half = computed(() => this.max() / 2);
  protected readonly labelEvery = computed(() => Math.max(1, Math.ceil(this.days().length / 10)));
}
