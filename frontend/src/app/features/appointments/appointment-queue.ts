import { Component, OnInit, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Button } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { Message } from 'primeng/message';
import { Select } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { AuthService } from '../../core/auth.service';
import { Roles } from '../../core/models';
import { problemMessages } from '../../core/problem';
import { Appointment, DoctorSummary, timeOf } from './appointment.models';
import { AppointmentService } from './appointment.service';
import { ConsultationService } from '../consultations/consultation.service';

/** One doctor's appointments for a day. Doctors see their own queue; others pick a doctor. */
@Component({
  selector: 'app-appointment-queue',
  imports: [FormsModule, RouterLink, TableModule, Button, Message, Select, InputText],
  templateUrl: './appointment-queue.html',
})
export class AppointmentQueue implements OnInit {
  private readonly appointments = inject(AppointmentService);
  private readonly auth = inject(AuthService);
  private readonly consultations = inject(ConsultationService);
  private readonly router = inject(Router);

  /** Query parameters, bound by the router: ?date=2026-12-21&doctor=3 */
  readonly doctor = input<string | undefined>();
  readonly dateParam = input<string | undefined>(undefined, { alias: 'date' });

  protected readonly isDoctor = this.auth.hasAnyRole([Roles.Doctor]);
  protected readonly isOnlyDoctor = this.auth.hasAnyRole([Roles.Doctor]) && !this.auth.hasAnyRole([Roles.Admin]);
  protected readonly canSchedule = this.auth.hasAnyRole([Roles.Admin, Roles.Receptionist]);
  protected readonly doctors = signal<DoctorSummary[]>([]);
  protected readonly doctorId = signal<number | null>(null);
  protected readonly date = signal(new Date().toISOString().slice(0, 10));
  protected readonly items = signal<Appointment[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly time = timeOf;

  ngOnInit(): void {
    if (this.dateParam()) this.date.set(this.dateParam()!);
    if (this.isOnlyDoctor) { this.load(); return; }
    this.appointments.doctors().subscribe(d => {
      this.doctors.set(d);
      this.doctorId.set(this.doctor() ? Number(this.doctor()) : (d[0]?.id ?? null));
      this.load();
    });
  }

  protected setDoctor(id: number | null): void { this.doctorId.set(id); this.load(); }
  protected setDate(date: string): void { if (date) { this.date.set(date); this.load(); } }

  /** Starts the visit, or resumes it when it was already started. */
  protected consult(a: Appointment): void {
    this.consultations.start(a.id).subscribe({
      next: c => void this.router.navigate(['/consultations', c.id]),
      error: e => this.error.set(problemMessages(e)[0]),
    });
  }

  protected checkIn(a: Appointment): void { this.act(this.appointments.checkIn(a.id)); }
  protected noShow(a: Appointment): void { this.act(this.appointments.noShow(a.id)); }
  protected cancel(a: Appointment): void {
    const reason = prompt(`Cancel ${a.patientName}'s appointment? Reason:`);
    if (reason?.trim()) this.act(this.appointments.cancel(a.id, reason.trim()));
  }

  private act(request: ReturnType<AppointmentService['checkIn']>): void {
    this.error.set(null);
    request.subscribe({ next: () => this.load(), error: e => { this.error.set(problemMessages(e)[0]); this.load(); } });
  }

  private load(): void {
    if (!this.isOnlyDoctor && this.doctorId() === null) return;
    this.loading.set(true);
    this.appointments.queue(this.isOnlyDoctor ? null : this.doctorId(), this.date()).subscribe({
      next: a => { this.items.set(a); this.loading.set(false); },
      error: e => { this.error.set(problemMessages(e)[0]); this.loading.set(false); },
    });
  }
}
