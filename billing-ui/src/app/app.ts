import { Component, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './core/services/auth.service';

@Component({
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  readonly authService = inject(AuthService);
  readonly reportsMenuOpen = signal(false);

  toggleReportsMenu(): void {
    this.reportsMenuOpen.update((v) => !v);
  }

  closeReportsMenu(): void {
    this.reportsMenuOpen.set(false);
  }
}
