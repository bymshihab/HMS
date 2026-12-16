import { Component, OnInit, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Button } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { Message } from 'primeng/message';
import { Select } from 'primeng/select';
import { problemMessages } from '../../core/problem';
import { BedService, WARD_TYPES, Ward } from './ipd.models';
import { IpdService } from './ipd.service';

/** Admin setup of wards and the beds in them. */
@Component({
  selector: 'app-ward-setup',
  imports: [ReactiveFormsModule, InputText, Select, Button, Message],
  template: `
    <header class="page-header"><h1>Ward setup</h1></header>
    @if (error()) { <p-message severity="error" [text]="error()!" /> }

    <form class="form" [formGroup]="wardForm" (ngSubmit)="addWard()">
      <fieldset>
        <legend>Add ward</legend>
        <div class="grid">
          <label>Name <input pInputText formControlName="name" /></label>
          <label>Type <p-select formControlName="wardType" [options]="wardTypes" appendTo="body" /></label>
        </div>
        <p-button type="submit" label="Add ward" icon="pi pi-plus" />
      </fieldset>
    </form>

    <form class="form" [formGroup]="bedForm" (ngSubmit)="addBed()">
      <fieldset>
        <legend>Add bed</legend>
        <div class="grid">
          <label>Ward <p-select formControlName="wardId" [options]="wards()" optionLabel="name" optionValue="id" placeholder="Select a ward" appendTo="body" /></label>
          <label>Bed number <input pInputText formControlName="bedNo" /></label>
          <label>Daily charge
            <p-select formControlName="serviceId" [options]="services()" optionValue="id" placeholder="Select a service" appendTo="body">
              <ng-template #selectedItem let-s>{{ s.name }}</ng-template>
              <ng-template let-s #item>{{ s.name }} ({{ s.price }})</ng-template>
            </p-select>
          </label>
        </div>
        <p-button type="submit" label="Add bed" icon="pi pi-plus" />
      </fieldset>
    </form>
    @if (message()) { <p-message severity="success" [text]="message()!" /> }
  `,
})
export class WardSetup implements OnInit {
  private readonly ipd = inject(IpdService);

  protected readonly wardTypes = WARD_TYPES;
  protected readonly wards = signal<Ward[]>([]);
  protected readonly services = signal<BedService[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly message = signal<string | null>(null);

  protected readonly wardForm = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    wardType: new FormControl<(typeof WARD_TYPES)[number]>('General', { nonNullable: true }),
  });
  protected readonly bedForm = new FormGroup({
    wardId: new FormControl<number | null>(null, [Validators.required]),
    bedNo: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    serviceId: new FormControl<number | null>(null, [Validators.required]),
  });

  ngOnInit(): void {
    this.loadWards();
    this.ipd.bedServices().subscribe(s => this.services.set(s));
  }

  protected addWard(): void {
    if (this.wardForm.invalid) return;
    const { name, wardType } = this.wardForm.getRawValue();
    this.run(this.ipd.createWard(name.trim(), wardType), `Ward ${name.trim()} added.`, () => {
      this.wardForm.controls.name.reset('');
      this.loadWards();
    });
  }

  protected addBed(): void {
    const v = this.bedForm.getRawValue();
    if (this.bedForm.invalid) return;
    this.run(this.ipd.createBed(v.wardId!, v.bedNo.trim(), v.serviceId!), `Bed ${v.bedNo.trim()} added.`, () => this.bedForm.controls.bedNo.reset(''));
  }

  private run(request: ReturnType<IpdService['createBed']>, success: string, then: () => void): void {
    this.error.set(null);
    this.message.set(null);
    request.subscribe({
      next: () => { this.message.set(success); then(); },
      error: e => this.error.set(problemMessages(e)[0]),
    });
  }

  private loadWards(): void { this.ipd.wards().subscribe(w => this.wards.set(w)); }
}
