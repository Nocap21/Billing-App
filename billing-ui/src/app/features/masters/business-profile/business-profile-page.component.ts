import { Component, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { finalize } from 'rxjs';
import { AuthService } from '../../../core/services/auth.service';
import { MastersService } from '../../../core/services/masters.service';
import { extractApiErrorMessage } from '../../../core/utils/api-error.util';

@Component({
  selector: 'app-business-profile-page',
  standalone: true,
  imports: [ReactiveFormsModule],
  templateUrl: './business-profile-page.component.html',
})
export class BusinessProfilePageComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly mastersService = inject(MastersService);
  readonly authService = inject(AuthService);

  readonly isLoading = signal(true);
  readonly isSaving = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);

  readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    stateCode: ['', [Validators.required, Validators.pattern(/^\d{2}$/)]],
    gstin: ['', [Validators.maxLength(15)]],
    address: ['', [Validators.maxLength(500)]],
  });

  ngOnInit(): void {
    this.mastersService
      .getBusinessProfile()
      .pipe(finalize(() => this.isLoading.set(false)))
      .subscribe({
        next: (profile) => {
          this.form.reset({
            name: profile.name,
            stateCode: profile.stateCode,
            gstin: profile.gstin ?? '',
            address: profile.address ?? '',
          });
          if (!this.authService.isAdmin()) {
            this.form.disable();
          }
        },
        error: (err) => {
          this.errorMessage.set(extractApiErrorMessage(err, 'Failed to load business profile.'));
        },
      });
  }

  onSubmit(): void {
    if (!this.authService.isAdmin()) {
      return;
    }

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.isSaving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    const raw = this.form.getRawValue();
    this.mastersService
      .updateBusinessProfile({
        name: raw.name,
        stateCode: raw.stateCode.trim(),
        gstin: raw.gstin.trim() || null,
        address: raw.address.trim() || null,
      })
      .pipe(finalize(() => this.isSaving.set(false)))
      .subscribe({
        next: (updated) => {
          this.form.reset({
            name: updated.name,
            stateCode: updated.stateCode,
            gstin: updated.gstin ?? '',
            address: updated.address ?? '',
          });
          this.successMessage.set('Business profile updated.');
        },
        error: (err) => {
          this.errorMessage.set(extractApiErrorMessage(err, 'Failed to update business profile.'));
        },
      });
  }
}
