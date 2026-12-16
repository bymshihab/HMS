import { Component, inject } from '@angular/core';
import { AuthService } from '../../core/auth.service';

@Component({
  selector: 'app-home',
  template: `
    <h1>Welcome, {{ auth.user()?.fullName }}</h1>
    <p>You are working in <strong>{{ auth.activeBranch()?.name }}</strong>. Pick a section from the menu.</p>
  `,
})
export class Home {
  protected readonly auth = inject(AuthService);
}
