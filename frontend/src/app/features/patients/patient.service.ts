import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult, PatientDetail, PatientInput, PatientSummary } from './patient.models';

@Injectable({ providedIn: 'root' })
export class PatientService {
  private readonly http = inject(HttpClient);

  search(q: string, page: number, pageSize: number): Observable<PagedResult<PatientSummary>> {
    const params = new HttpParams().set('q', q).set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedResult<PatientSummary>>('/api/patients', { params });
  }

  get(id: number): Observable<PatientDetail> {
    return this.http.get<PatientDetail>(`/api/patients/${id}`);
  }

  register(patient: PatientInput, confirmNotDuplicate: boolean): Observable<PatientDetail> {
    return this.http.post<PatientDetail>('/api/patients', { patient, confirmNotDuplicate });
  }

  update(id: number, patient: PatientInput, rowVersion: string): Observable<PatientDetail> {
    return this.http.put<PatientDetail>(`/api/patients/${id}`, { patient, rowVersion });
  }
}
