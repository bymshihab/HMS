import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import { FormArray, FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Button } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { Message } from 'primeng/message';
import { Select } from 'primeng/select';
import { problemMessages } from '../../core/problem';
import { ScheduleEntry, Staff, WEEKDAYS, Weekday } from './staff.models';
import { StaffService } from './staff.service';

const entryGroup = (e?: ScheduleEntry) =>
  new FormGroup({
    dayOfWeek: new FormControl<Weekday>(e?.dayOfWeek ?? 'Monday', { nonNullable: true }),
    startTime: new FormControl(e?.startTime.slice(0, 5) ?? '09:00', { nonNullable: true, validators: [Validators.required] }),
    endTime: new FormControl(e?.endTime.slice(0, 5) ?? '13:00', { nonNullable: true, validators: [Validators.required] }),
    slotMinutes: new FormControl(e?.slotMinutes ?? 15, { nonNullable: true, validators: [Validators.min(5), Validators.max(120)] }),
  });

/** Edits the doctor's whole weekly schedule; saving replaces it. */
@Component({
  selector: 'app-schedule-editor',
  imports: [ReactiveFormsModule, RouterLink, InputText, Select, Button, Message],
  templateUrl: './schedule-editor.html',
  styleUrl: './schedule-editor.scss',
})
export class ScheduleEditor implements OnInit {
  private readonly staffService = inject(StaffService);

  /** The staff id from the route; the doctor id is read from that record. */
  readonly id = input.required<number, unknown>({ transform: numberAttribute });

  protected readonly days = WEEKDAYS;
  protected readonly staff = signal<Staff | null>(null);
  protected readonly saving = signal(false);
  protected readonly saved = signal(false);
  protected readonly errors = signal<string[]>([]);
  protected readonly entries = new FormArray<ReturnType<typeof entryGroup>>([]);

  ngOnInit(): void {
    this.staffService.get(this.id()).subscribe({
      next: s => {
        this.staff.set(s);
        if (!s.doctor) { this.errors.set(['This staff member is not a doctor.']); return; }
        this.staffService.schedule(s.doctor.id).subscribe(list => list.forEach(e => this.entries.push(entryGroup(e))));
      },
      error: e => this.errors.set(problemMessages(e)),
    });
  }

  protected add(): void { this.entries.push(entryGroup()); this.saved.set(false); }
  protected remove(i: number): void { this.entries.removeAt(i); this.saved.set(false); }

  protected save(): void {
    const doctor = this.staff()?.doctor;
    if (!doctor) return;
    this.entries.markAllAsTouched();
    if (this.entries.invalid) return;

    this.saving.set(true);
    this.errors.set([]);
    const body: ScheduleEntry[] = this.entries.getRawValue().map(e => ({
      ...e, startTime: `${e.startTime}:00`, endTime: `${e.endTime}:00`,
    }));
    this.staffService.saveSchedule(doctor.id, body).subscribe({
      next: () => { this.saving.set(false); this.saved.set(true); },
      error: e => { this.saving.set(false); this.errors.set(problemMessages(e)); },
    });
  }
}
