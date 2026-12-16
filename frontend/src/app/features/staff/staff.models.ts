export type StaffType = 'Doctor' | 'Nurse' | 'Receptionist' | 'Billing' | 'Admin' | 'Other';
export const STAFF_TYPES: StaffType[] = ['Doctor', 'Nurse', 'Receptionist', 'Billing', 'Admin', 'Other'];

export interface DoctorInput { specialty: string; licenseNo: string; defaultSlotMinutes: number; }

export interface StaffInput {
  employeeNo: string; fullName: string; staffType: StaffType; phone: string | null; email: string | null;
  departmentId: number | null; doctor: DoctorInput | null;
}

export interface Staff extends Omit<StaffInput, 'doctor'> {
  id: number; isActive: boolean; hasLogin: boolean; rowVersion: string;
  doctor: (DoctorInput & { id: number }) | null;
}

export interface Department { id: number; name: string; isActive: boolean; }

export type Weekday = 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday';
export const WEEKDAYS: Weekday[] = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];

export interface ScheduleEntry { dayOfWeek: Weekday; startTime: string; endTime: string; slotMinutes: number; }
