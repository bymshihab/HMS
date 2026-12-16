import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import { FormArray, FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Button } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { Message } from 'primeng/message';
import { Select } from 'primeng/select';
import { AuthService } from '../../core/auth.service';
import { Roles } from '../../core/models';
import { problemMessages } from '../../core/problem';
import {
  BLOOD_GROUPS, DuplicateWarning, GENDERS, PatientDetail, PatientInput, SEVERITIES,
} from './patient.models';
import { PatientService } from './patient.service';

const contactGroup = () =>
  new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(150)] }),
    relationship: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(50)] }),
    phone: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(30)] }),
  });

const allergyGroup = () =>
  new FormGroup({
    allergen: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(150)] }),
    reaction: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(200)] }),
    severity: new FormControl<'Mild' | 'Moderate' | 'Severe'>('Mild', { nonNullable: true }),
  });

/** Registers a new patient (no id) or views/edits an existing one. */
@Component({
  selector: 'app-patient-form',
  imports: [ReactiveFormsModule, RouterLink, InputText, Select, Button, Message],
  templateUrl: './patient-form.html',
  styleUrl: './patient-form.scss',
})
export class PatientForm implements OnInit {
  private readonly patients = inject(PatientService);
  private readonly router = inject(Router);
  protected readonly canEdit = inject(AuthService).hasAnyRole([Roles.Admin, Roles.Receptionist]);

  /** Bound from the :id route parameter; absent when registering. */
  readonly id = input<number | undefined, unknown>(undefined, {
    transform: v => (v === undefined ? undefined : numberAttribute(v)),
  });

  protected readonly genders = GENDERS;
  protected readonly bloodGroups = BLOOD_GROUPS;
  protected readonly severities = SEVERITIES;

  protected readonly form = new FormGroup({
    firstName: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(100)] }),
    lastName: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(100)] }),
    dateOfBirth: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    gender: new FormControl<'M' | 'F' | 'O' | null>(null, { validators: [Validators.required] }),
    phone: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(30)] }),
    email: new FormControl('', { nonNullable: true, validators: [Validators.email, Validators.maxLength(200)] }),
    address: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(300)] }),
    nationalId: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(30)] }),
    bloodGroup: new FormControl<string | null>(null),
    emergencyContacts: new FormArray<ReturnType<typeof contactGroup>>([]),
    allergies: new FormArray<ReturnType<typeof allergyGroup>>([]),
  });

  protected readonly today = new Date().toISOString().slice(0, 10);
  protected readonly loaded = signal<PatientDetail | null>(null);
  protected readonly saving = signal(false);
  protected readonly errors = signal<string[]>([]);
  protected readonly duplicates = signal<DuplicateWarning | null>(null);

  ngOnInit(): void {
    const id = this.id();
    if (!this.canEdit) this.form.disable();
    if (id === undefined) return;
    this.patients.get(id).subscribe({
      next: p => {
        this.loaded.set(p);
        this.fill(p);
      },
      error: e => this.errors.set(problemMessages(e)),
    });
  }

  protected addContact(): void { this.form.controls.emergencyContacts.push(contactGroup()); }
  protected removeContact(i: number): void { this.form.controls.emergencyContacts.removeAt(i); }
  protected addAllergy(): void { this.form.controls.allergies.push(allergyGroup()); }
  protected removeAllergy(i: number): void { this.form.controls.allergies.removeAt(i); }

  protected invalid(c: { invalid: boolean; touched: boolean }): boolean {
    return c.invalid && c.touched;
  }

  protected save(confirmNotDuplicate = false): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) return;

    this.saving.set(true);
    this.errors.set([]);
    this.duplicates.set(null);

    const input = this.toInput();
    const existing = this.loaded();
    const request = existing
      ? this.patients.update(existing.id, input, existing.rowVersion)
      : this.patients.register(input, confirmNotDuplicate);

    request.subscribe({
      next: p => {
        this.saving.set(false);
        this.loaded.set(p);
        this.fill(p);
        if (!existing) void this.router.navigate(['/patients', p.id]);
      },
      error: (e: unknown) => {
        this.saving.set(false);
        const body = e instanceof HttpErrorResponse ? (e.error as Partial<DuplicateWarning> | null) : null;
        if (body?.candidates) this.duplicates.set(body as DuplicateWarning);
        else this.errors.set(problemMessages(e));
      },
    });
  }

  private fill(p: PatientDetail): void {
    const { emergencyContacts, allergies } = this.form.controls;
    emergencyContacts.clear();
    allergies.clear();
    p.emergencyContacts.forEach(() => this.addContact());
    p.allergies.forEach(() => this.addAllergy());
    this.form.reset({
      firstName: p.firstName, lastName: p.lastName, dateOfBirth: p.dateOfBirth, gender: p.gender, phone: p.phone,
      email: p.email ?? '', address: p.address ?? '', nationalId: p.nationalId ?? '', bloodGroup: p.bloodGroup,
      emergencyContacts: p.emergencyContacts,
      allergies: p.allergies.map(a => ({ ...a, reaction: a.reaction ?? '' })),
    });
  }

  private toInput(): PatientInput {
    const v = this.form.getRawValue();
    const blank = (s: string) => (s.trim() === '' ? null : s.trim());
    return {
      firstName: v.firstName, lastName: v.lastName, dateOfBirth: v.dateOfBirth, gender: v.gender!, phone: v.phone,
      email: blank(v.email), address: blank(v.address), nationalId: blank(v.nationalId), bloodGroup: v.bloodGroup,
      emergencyContacts: v.emergencyContacts,
      allergies: v.allergies.map(a => ({ ...a, reaction: blank(a.reaction) })),
    };
  }
}
