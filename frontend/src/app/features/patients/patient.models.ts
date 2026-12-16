export type Gender = 'M' | 'F' | 'O';
export type AllergySeverity = 'Mild' | 'Moderate' | 'Severe';

export const GENDERS: { label: string; value: Gender }[] = [
  { label: 'Male', value: 'M' },
  { label: 'Female', value: 'F' },
  { label: 'Other', value: 'O' },
];
export const BLOOD_GROUPS = ['A+', 'A-', 'B+', 'B-', 'AB+', 'AB-', 'O+', 'O-'];
export const SEVERITIES: AllergySeverity[] = ['Mild', 'Moderate', 'Severe'];

export interface EmergencyContact { name: string; relationship: string; phone: string; }
export interface Allergy { allergen: string; reaction: string | null; severity: AllergySeverity; }

export interface PatientSummary {
  id: number; mrn: string; firstName: string; lastName: string; dateOfBirth: string; gender: Gender; phone: string;
}

export interface PatientInput {
  firstName: string; lastName: string; dateOfBirth: string; gender: Gender; phone: string;
  email: string | null; address: string | null; nationalId: string | null; bloodGroup: string | null;
  emergencyContacts: EmergencyContact[]; allergies: Allergy[];
}

export interface PatientDetail extends PatientInput {
  id: number; mrn: string; registeredBranchId: number; rowVersion: string;
}

export interface PagedResult<T> { items: T[]; total: number; }

/** Body of the 409 the API returns when a likely duplicate exists. */
export interface DuplicateWarning { title: string; candidates: PatientSummary[]; }
