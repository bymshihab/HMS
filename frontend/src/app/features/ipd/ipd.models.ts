export type BedStatus = 'Available' | 'Occupied' | 'Cleaning' | 'Maintenance';
export type WardType = 'General' | 'Private' | 'ICU' | 'Maternity' | 'Pediatric' | 'Emergency';
export const WARD_TYPES: WardType[] = ['General', 'Private', 'ICU', 'Maternity', 'Pediatric', 'Emergency'];
export type AdmissionStatus = 'Requested' | 'Admitted' | 'Discharged' | 'Cancelled';

export interface BoardBed {
  id: number; bedNo: string; status: BedStatus; serviceName: string; admissionId: number | null;
  patientName: string | null; mrn: string | null; occupiedSince: string | null; rowVersion: string;
}
export interface BoardWard { id: number; name: string; wardType: WardType; beds: BoardBed[]; }
export interface Occupancy { total: number; occupied: number; available: number; cleaning: number; maintenance: number; }
export interface Board { wards: BoardWard[]; summary: Occupancy; }

export interface Ward { id: number; name: string; wardType: WardType; isActive: boolean; }
export interface BedService { id: number; code: string; name: string; price: number; }

export interface Admission {
  id: number; patientId: number; patientName: string; mrn: string; admittingDoctorId: number; doctorName: string;
  status: AdmissionStatus; requestedAt: string; admittedAt: string | null; dischargedAt: string | null;
  reason: string | null; dischargeSummary: string | null;
  bed: { bedId: number; bedNo: string; wardName: string; since: string } | null; rowVersion: string;
}

export interface BedOption { id: number; label: string; }
