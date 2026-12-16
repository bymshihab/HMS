export interface Branch { id: number; code: string; name: string; }

export interface User {
  id: string;
  email: string;
  fullName: string;
  roles: string[];
  branches: Branch[];
  activeBranchId: number;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  user: User;
}

/** Mirrors the backend Roles class. */
export const Roles = {
  Admin: 'Admin',
  Receptionist: 'Receptionist',
  Doctor: 'Doctor',
  Nurse: 'Nurse',
  Billing: 'Billing',
  Management: 'Management',
} as const;

/** RFC 7807 problem details as returned by the API. */
export interface ProblemDetails {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}
