import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Admission, AdmissionStatus, BedService, BedStatus, Board, Ward, WardType } from './ipd.models';

@Injectable({ providedIn: 'root' })
export class IpdService {
  private readonly http = inject(HttpClient);

  board(): Observable<Board> { return this.http.get<Board>('/api/ipd/board'); }
  wards(): Observable<Ward[]> { return this.http.get<Ward[]>('/api/ipd/wards'); }
  bedServices(): Observable<BedService[]> { return this.http.get<BedService[]>('/api/services', { params: new HttpParams().set('category', 'Bed') }); }

  createWard(name: string, wardType: WardType): Observable<Ward> { return this.http.post<Ward>('/api/ipd/wards', { name, wardType }); }
  createBed(wardId: number, bedNo: string, serviceId: number): Observable<unknown> {
    return this.http.post(`/api/ipd/wards/${wardId}/beds`, { bedNo, serviceId });
  }
  setBedStatus(bedId: number, status: BedStatus, rowVersion: string): Observable<void> {
    return this.http.post<void>(`/api/ipd/beds/${bedId}/status`, { status, rowVersion });
  }

  admissions(status?: AdmissionStatus): Observable<Admission[]> {
    return this.http.get<Admission[]>('/api/admissions', { params: status ? new HttpParams().set('status', status) : undefined });
  }
  requestAdmission(patientId: number, reason: string | null): Observable<Admission> {
    return this.http.post<Admission>('/api/admissions', { patientId, reason });
  }
  admit(id: number, bedId: number): Observable<Admission> { return this.http.post<Admission>(`/api/admissions/${id}/admit`, { bedId }); }
  transfer(id: number, bedId: number): Observable<Admission> { return this.http.post<Admission>(`/api/admissions/${id}/transfer`, { bedId }); }
  discharge(id: number, summary: string): Observable<Admission> { return this.http.post<Admission>(`/api/admissions/${id}/discharge`, { summary }); }
  cancel(id: number): Observable<Admission> { return this.http.post<Admission>(`/api/admissions/${id}/cancel`, {}); }
}
