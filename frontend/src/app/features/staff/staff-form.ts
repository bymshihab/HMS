import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Button } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { Message } from 'primeng/message';
import { Select } from 'primeng/select';
import { problemMessages } from '../../core/problem';
import { Department, STAFF_TYPES, Staff, StaffInput, StaffType } from './staff.models';
import { StaffService } from './staff.service';

/** Adds a staff member (optionally with a login) or edits an existing one. */
@Component({
  selector: 'app-staff-form',
  imports: [ReactiveFormsModule, RouterLink, InputText, Select, Button, Message],
  templateUrl: './staff-form.html',
})
export class StaffForm implements OnInit {
  private readonly staffService = inject(StaffService);
  private readonly router = inject(Router);

  readonly id = input<number | undefined, unknown>(undefined, {
    transform: v => (v === undefined ? undefined : numberAttribute(v)),
  });

  protected readonly types = STAFF_TYPES;
  protected readonly departments = signal<Department[]>([]);
  protected readonly loaded = signal<Staff | null>(null);
  protected readonly saving = signal(false);
  protected readonly errors = signal<string[]>([]);

  protected readonly form = new FormGroup({
    employeeNo: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(30)] }),
    fullName: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(150)] }),
    staffType: new FormControl<StaffType>('Nurse', { nonNullable: true }),
    phone: new FormControl('', { nonNullable: true }),
    email: new FormControl('', { nonNullable: true, validators: [Validators.email] }),
    departmentId: new FormControl<number | null>(null),
    isActive: new FormControl(true, { nonNullable: true }),
    specialty: new FormControl('', { nonNullable: true }),
    licenseNo: new FormControl('', { nonNullable: true }),
    slotMinutes: new FormControl(15, { nonNullable: true, validators: [Validators.min(5), Validators.max(120)] }),
    loginEmail: new FormControl('', { nonNullable: true, validators: [Validators.email] }),
    loginPassword: new FormControl('', { nonNullable: true }),
  });

  protected get isDoctor(): boolean { return this.form.controls.staffType.value === 'Doctor'; }
  protected get canHaveLogin(): boolean { return this.form.controls.staffType.value !== 'Other'; }

  ngOnInit(): void {
    this.staffService.departments().subscribe(d => this.departments.set(d));
    const id = this.id();
    if (id === undefined) return;
    this.staffService.get(id).subscribe({
      next: s => { this.loaded.set(s); this.fill(s); },
      error: e => this.errors.set(problemMessages(e)),
    });
  }

  protected invalid(c: { invalid: boolean; touched: boolean }): boolean { return c.invalid && c.touched; }

  protected save(): void {
    const v = this.form.getRawValue();
    this.form.markAllAsTouched();
    const existing = this.loaded();
    const problems: string[] = [];
    if (this.isDoctor && (!v.specialty.trim() || !v.licenseNo.trim())) problems.push('Specialty and license number are required for doctors.');
    if (!existing && (v.loginEmail || v.loginPassword) && !(v.loginEmail && v.loginPassword)) problems.push('A login needs both an email and a password.');
    this.errors.set(problems);
    if (this.form.invalid || problems.length) return;

    const blank = (s: string) => (s.trim() === '' ? null : s.trim());
    const input: StaffInput = {
      employeeNo: v.employeeNo, fullName: v.fullName, staffType: v.staffType, phone: blank(v.phone), email: blank(v.email),
      departmentId: v.departmentId,
      doctor: this.isDoctor ? { specialty: v.specialty, licenseNo: v.licenseNo, defaultSlotMinutes: v.slotMinutes } : null,
    };

    this.saving.set(true);
    const request = existing
      ? this.staffService.update(existing.id, input, v.isActive, existing.rowVersion)
      : this.staffService.create(input, v.loginEmail ? { email: v.loginEmail, password: v.loginPassword } : null);
    request.subscribe({
      next: s => {
        this.saving.set(false);
        void this.router.navigateByUrl(s.doctor && !existing ? `/staff/${s.id}/schedule` : '/staff');
      },
      error: e => { this.saving.set(false); this.errors.set(problemMessages(e)); },
    });
  }

  private fill(s: Staff): void {
    this.form.reset({
      employeeNo: s.employeeNo, fullName: s.fullName, staffType: s.staffType, phone: s.phone ?? '', email: s.email ?? '',
      departmentId: s.departmentId, isActive: s.isActive, specialty: s.doctor?.specialty ?? '',
      licenseNo: s.doctor?.licenseNo ?? '', slotMinutes: s.doctor?.defaultSlotMinutes ?? 15,
    });
    this.form.controls.staffType.disable(); // the type is fixed once created
  }
}
