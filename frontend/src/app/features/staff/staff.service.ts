import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Department, ScheduleEntry, Staff, StaffInput } from './staff.models';

@Injectable({ providedIn: 'root' })
export class StaffService {
  private readonly http = inject(HttpClient);

  list(): Observable<Staff[]> { return this.http.get<Staff[]>('/api/staff'); }
  get(id: number): Observable<Staff> { return this.http.get<Staff>(`/api/staff/${id}`); }

  create(staff: StaffInput, login: { email: string; password: string } | null): Observable<Staff> {
    return this.http.post<Staff>('/api/staff', { staff, login });
  }

  update(id: number, staff: StaffInput, isActive: boolean, rowVersion: string): Observable<Staff> {
    return this.http.put<Staff>(`/api/staff/${id}`, { staff, isActive, rowVersion });
  }

  remove(id: number): Observable<void> { return this.http.delete<void>(`/api/staff/${id}`); }

  departments(): Observable<Department[]> { return this.http.get<Department[]>('/api/departments'); }

  schedule(doctorId: number): Observable<ScheduleEntry[]> {
    return this.http.get<ScheduleEntry[]>(`/api/doctors/${doctorId}/schedule`);
  }

  saveSchedule(doctorId: number, entries: ScheduleEntry[]): Observable<ScheduleEntry[]> {
    return this.http.put<ScheduleEntry[]>(`/api/doctors/${doctorId}/schedule`, { entries });
  }
}
