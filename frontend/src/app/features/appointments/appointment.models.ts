export type AppointmentStatus = 'Booked' | 'CheckedIn' | 'InConsultation' | 'Completed' | 'Cancelled' | 'NoShow';

export interface DoctorSummary { id: number; fullName: string; specialty: string; defaultSlotMinutes: number; }
export interface Slot { startAt: string; endAt: string; isFree: boolean; }

export interface Appointment {
  id: number; patientId: number; patientName: string; mrn: string; doctorId: number; doctorName: string;
  startAt: string; endAt: string; status: AppointmentStatus; reason: string | null; cancelReason: string | null;
  rowVersion: string;
}

/** Appointment times are hospital wall-clock strings such as 2026-12-21T09:20:00; show them without converting. */
export const timeOf = (iso: string) => iso.slice(11, 16);
export const dateOf = (iso: string) => iso.slice(0, 10);
