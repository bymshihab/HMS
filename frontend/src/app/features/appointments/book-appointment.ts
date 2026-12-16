import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import { FormControl, FormsModule, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Button } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { Message } from 'primeng/message';
import { Select } from 'primeng/select';
import { problemMessages } from '../../core/problem';
import { PatientSummary } from '../patients/patient.models';
import { PatientPicker } from '../patients/patient-picker';
import { DoctorSummary, dateOf, timeOf } from './appointment.models';
import { AppointmentService } from './appointment.service';
import { SlotPicker } from './slot-picker';

/** Books a new appointment, or with an :id moves an existing one to another slot. */
@Component({
  selector: 'app-book-appointment',
  imports: [ReactiveFormsModule, FormsModule, RouterLink, InputText, Select, Button, Message, SlotPicker, PatientPicker],
  templateUrl: './book-appointment.html',
})
export class BookAppointment implements OnInit {
  private readonly appointments = inject(AppointmentService);
  private readonly router = inject(Router);

  /** Set when rescheduling. */
  readonly id = input<number | undefined, unknown>(undefined, {
    transform: v => (v === undefined ? undefined : numberAttribute(v)),
  });

  protected readonly doctors = signal<DoctorSummary[]>([]);
  protected readonly doctorId = signal<number | null>(null);
  protected readonly date = signal(new Date().toISOString().slice(0, 10));
  protected readonly slot = signal<string | null>(null);
  protected readonly patient = signal<PatientSummary | null>(null);
  protected readonly rowVersion = signal('');
  protected readonly reason = new FormControl('', { nonNullable: true });
  protected readonly saving = signal(false);
  protected readonly errors = signal<string[]>([]);
  protected readonly time = timeOf;

  ngOnInit(): void {
    this.appointments.doctors().subscribe(d => this.doctors.set(d));
    const id = this.id();
    if (id === undefined) return;
    this.appointments.get(id).subscribe({
      next: a => {
        this.doctorId.set(a.doctorId);
        this.date.set(dateOf(a.startAt));
        this.rowVersion.set(a.rowVersion);
        this.patient.set({ id: a.patientId, mrn: a.mrn, firstName: a.patientName, lastName: '', dateOfBirth: '', gender: 'O', phone: '' });
      },
      error: e => this.errors.set(problemMessages(e)),
    });
  }

  protected chooseDoctor(id: number | null): void { this.doctorId.set(id); this.slot.set(null); }
  protected chooseDate(date: string): void { this.date.set(date); this.slot.set(null); }

  protected save(): void {
    const patient = this.patient();
    const doctorId = this.doctorId();
    const startAt = this.slot();
    if (!patient || !doctorId || !startAt) {
      this.errors.set(['Choose a patient, a doctor and a time.']);
      return;
    }
    this.saving.set(true);
    this.errors.set([]);
    const id = this.id();
    const request = id === undefined
      ? this.appointments.book(patient.id, doctorId, startAt, this.reason.value.trim() || null)
      : this.appointments.reschedule(id, startAt, this.rowVersion());
    request.subscribe({
      next: a => void this.router.navigate(['/appointments'], { queryParams: { date: dateOf(a.startAt), doctor: a.doctorId } }),
      error: e => { this.saving.set(false); this.errors.set(problemMessages(e)); this.slot.set(null); },
    });
  }
}
