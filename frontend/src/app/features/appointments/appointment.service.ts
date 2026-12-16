import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Appointment, DoctorSummary, Slot } from './appointment.models';

@Injectable({ providedIn: 'root' })
export class AppointmentService {
  private readonly http = inject(HttpClient);

  doctors(): Observable<DoctorSummary[]> { return this.http.get<DoctorSummary[]>('/api/doctors'); }

  slots(doctorId: number, date: string): Observable<Slot[]> {
    return this.http.get<Slot[]>('/api/appointments/slots', { params: new HttpParams().set('doctorId', doctorId).set('date', date) });
  }

  queue(doctorId: number | null, date: string): Observable<Appointment[]> {
    let params = new HttpParams().set('date', date);
    if (doctorId !== null) params = params.set('doctorId', doctorId);
    return this.http.get<Appointment[]>('/api/appointments/queue', { params });
  }

  get(id: number): Observable<Appointment> { return this.http.get<Appointment>(`/api/appointments/${id}`); }

  book(patientId: number, doctorId: number, startAt: string, reason: string | null): Observable<Appointment> {
    return this.http.post<Appointment>('/api/appointments', { patientId, doctorId, startAt, reason });
  }

  reschedule(id: number, startAt: string, rowVersion: string): Observable<Appointment> {
    return this.http.put<Appointment>(`/api/appointments/${id}/reschedule`, { startAt, rowVersion });
  }

  cancel(id: number, reason: string): Observable<Appointment> {
    return this.http.post<Appointment>(`/api/appointments/${id}/cancel`, { reason });
  }

  checkIn(id: number): Observable<Appointment> { return this.http.post<Appointment>(`/api/appointments/${id}/check-in`, {}); }
  noShow(id: number): Observable<Appointment> { return this.http.post<Appointment>(`/api/appointments/${id}/no-show`, {}); }
}
