import { Allergy, Gender } from '../patients/patient.models';

export interface PrescriptionItem {
  medicineId: number; medicineName: string; dosage: string; frequency: string; durationDays: number; instructions: string | null;
}

export interface ConsultationFindings {
  complaint: string | null;
  bpSystolic: number | null; bpDiastolic: number | null; pulseBpm: number | null; temperatureC: number | null;
  spo2Percent: number | null; weightKg: number | null; heightCm: number | null;
  diagnosis: string | null; icdCode: string | null; notes: string | null;
}

export interface Consultation {
  id: number; appointmentId: number | null; doctorId: number; consultedAt: string; completedAt: string | null;
  patient: { id: number; mrn: string; fullName: string; dateOfBirth: string; gender: Gender; bloodGroup: string | null; allergies: Allergy[] };
  consultation: ConsultationFindings;
  prescription: { advice: string | null; items: PrescriptionItem[] } | null;
  rowVersion: string;
}

export interface Medicine { id: number; name: string; genericName: string | null; form: string | null; strength: string | null; isActive: boolean; }
export const medicineLabel = (m: Pick<Medicine, 'name' | 'strength' | 'form'>) =>
  [m.name, m.strength, m.form ? `(${m.form})` : null].filter(Boolean).join(' ');
