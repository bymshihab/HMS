import { Component, effect, inject, input, output, signal } from '@angular/core';
import { Message } from 'primeng/message';
import { problemMessages } from '../../core/problem';
import { Slot, timeOf } from './appointment.models';
import { AppointmentService } from './appointment.service';

/** Shows a doctor's slots for one day as buttons; taken slots are disabled. */
@Component({
  selector: 'app-slot-picker',
  imports: [Message],
  template: `
    @if (error()) { <p-message severity="error" [text]="error()!" /> }
    @if (doctorId() && date()) {
      <div class="slots" role="radiogroup" aria-label="Available times">
        @for (s of slots(); track s.startAt) {
          <button type="button" role="radio" [attr.aria-checked]="s.startAt === selected()"
                  [disabled]="!s.isFree" [class.selected]="s.startAt === selected()" (click)="pick(s)">
            {{ time(s.startAt) }}
          </button>
        } @empty {
          @if (!loading()) { <p>The doctor has no working hours on this day.</p> }
        }
      </div>
    }
  `,
  styles: `
    .slots { display: flex; flex-wrap: wrap; gap: .5rem; }
    button {
      padding: .5rem .9rem; border: 1px solid var(--p-content-border-color); border-radius: 6px;
      background: var(--p-content-background); cursor: pointer; font: inherit;
    }
    button:disabled { text-decoration: line-through; opacity: .5; cursor: not-allowed; }
    button.selected { background: var(--p-primary-color); color: var(--p-primary-contrast-color); border-color: transparent; }
  `,
})
export class SlotPicker {
  private readonly appointments = inject(AppointmentService);

  readonly doctorId = input<number | null>(null);
  readonly date = input<string>('');
  readonly selected = input<string | null>(null);
  readonly picked = output<string>();

  protected readonly slots = signal<Slot[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly time = timeOf;

  constructor() {
    effect(() => {
      const doctorId = this.doctorId();
      const date = this.date();
      if (!doctorId || !date) { this.slots.set([]); return; }
      this.loading.set(true);
      this.error.set(null);
      this.appointments.slots(doctorId, date).subscribe({
        next: s => { this.slots.set(s); this.loading.set(false); },
        error: e => { this.error.set(problemMessages(e)[0]); this.loading.set(false); },
      });
    });
  }

  protected pick(slot: Slot): void { this.picked.emit(slot.startAt); }
}
