import { Component, OnInit, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Button } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { Message } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { problemMessages } from '../../core/problem';
import { Medicine } from '../consultations/consultation.models';
import { ConsultationService } from '../consultations/consultation.service';

@Component({
  selector: 'app-medicine-catalog',
  imports: [ReactiveFormsModule, TableModule, InputText, Button, Message],
  templateUrl: './medicine-catalog.html',
})
export class MedicineCatalog implements OnInit {
  private readonly service = inject(ConsultationService);

  protected readonly items = signal<Medicine[]>([]);
  protected readonly editingId = signal<number | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly search = new FormControl('', { nonNullable: true });

  protected readonly form = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(150)] }),
    genericName: new FormControl('', { nonNullable: true }),
    form: new FormControl('', { nonNullable: true }),
    strength: new FormControl('', { nonNullable: true }),
    isActive: new FormControl(true, { nonNullable: true }),
  });

  ngOnInit(): void { this.load(); }

  protected load(): void {
    this.service.medicines(this.search.value.trim(), true).subscribe({
      next: m => this.items.set(m),
      error: e => this.error.set(problemMessages(e)[0]),
    });
  }

  protected edit(m: Medicine): void {
    this.editingId.set(m.id);
    this.form.reset({ name: m.name, genericName: m.genericName ?? '', form: m.form ?? '', strength: m.strength ?? '', isActive: m.isActive });
  }

  protected reset(): void {
    this.editingId.set(null);
    this.form.reset({ name: '', genericName: '', form: '', strength: '', isActive: true });
  }

  protected save(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const blank = (s: string) => (s.trim() === '' ? null : s.trim());
    this.error.set(null);
    this.service.saveMedicine(this.editingId(), {
      name: v.name.trim(), genericName: blank(v.genericName), form: blank(v.form), strength: blank(v.strength), isActive: v.isActive,
    }).subscribe({
      next: () => { this.reset(); this.load(); },
      error: e => this.error.set(problemMessages(e)[0]),
    });
  }
}
