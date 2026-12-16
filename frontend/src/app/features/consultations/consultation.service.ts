import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Consultation, ConsultationFindings, Medicine } from './consultation.models';

export interface PrescriptionBody {
  advice: string | null;
  items: { medicineId: number; dosage: string; frequency: string; durationDays: number; instructions: string | null }[];
}

@Injectable({ providedIn: 'root' })
export class ConsultationService {
  private readonly http = inject(HttpClient);

  start(appointmentId: number): Observable<Consultation> {
    return this.http.post<Consultation>('/api/consultations', { appointmentId });
  }

  get(id: number): Observable<Consultation> { return this.http.get<Consultation>(`/api/consultations/${id}`); }

  save(id: number, findings: ConsultationFindings, prescription: PrescriptionBody | null, rowVersion: string): Observable<Consultation> {
    return this.http.put<Consultation>(`/api/consultations/${id}`, { consultation: { ...findings, prescription }, rowVersion });
  }

  complete(id: number): Observable<Consultation> { return this.http.post<Consultation>(`/api/consultations/${id}/complete`, {}); }

  medicines(q: string, includeInactive = false): Observable<Medicine[]> {
    return this.http.get<Medicine[]>('/api/medicines', { params: new HttpParams().set('q', q).set('includeInactive', includeInactive) });
  }

  saveMedicine(id: number | null, m: Omit<Medicine, 'id'>): Observable<Medicine> {
    return id === null ? this.http.post<Medicine>('/api/medicines', m) : this.http.put<Medicine>(`/api/medicines/${id}`, m);
  }
}
