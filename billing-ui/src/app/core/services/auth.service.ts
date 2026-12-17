import { HttpClient } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';
import { AuthSession, CurrentUser, LoginRequest, LoginResponse } from '../models/auth.models';

const STORAGE_KEY = 'billing_auth_session';

@Injectable({
  providedIn: 'root',
})
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  private readonly _session = signal<AuthSession | null>(this.loadValidSession());

  readonly isAuthenticated = computed(() => {
    const session = this._session();
    return session !== null && Date.now() < session.expiryMs;
  });

  readonly email = computed(() => this._session()?.email ?? '');
  readonly role = computed(() => this._session()?.role ?? '');
  readonly isAdmin = computed(() => this.role() === 'Admin');

  login(request: LoginRequest): Observable<LoginResponse> {
    return this.http.post<LoginResponse>('/api/auth/login', request).pipe(
      tap((response) => {
        const expiryMs = this.resolveExpiryMs(response.token, response.expiry);
        const session: AuthSession = {
          token: response.token,
          expiryMs,
          email: response.email,
          role: response.role,
        };
        localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
        this._session.set(session);
      }),
    );
  }

  logout(): void {
    localStorage.removeItem(STORAGE_KEY);
    this._session.set(null);
    this.router.navigate(['/login']);
  }

  getToken(): string | null {
    const session = this._session();
    if (!session) {
      return null;
    }

    if (Date.now() >= session.expiryMs) {
      localStorage.removeItem(STORAGE_KEY);
      this._session.set(null);
      return null;
    }

    return session.token;
  }

  getMe(): Observable<CurrentUser> {
    return this.http.get<CurrentUser>('/api/auth/me');
  }

  checkAdmin(): Observable<{ message: string }> {
    return this.http.get<{ message: string }>('/api/auth/admin-check');
  }

  private loadValidSession(): AuthSession | null {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) {
      return null;
    }

    try {
      const parsed = JSON.parse(raw) as AuthSession;
      if (!parsed.token || !parsed.expiryMs || Date.now() >= parsed.expiryMs) {
        localStorage.removeItem(STORAGE_KEY);
        return null;
      }
      return parsed;
    } catch {
      localStorage.removeItem(STORAGE_KEY);
      return null;
    }
  }

  private resolveExpiryMs(token: string, fallbackIso: string): number {
    try {
      const payloadPart = token.split('.')[1];
      if (payloadPart) {
        const base64 = payloadPart.replace(/-/g, '+').replace(/_/g, '/');
        const payload = JSON.parse(atob(base64)) as { exp?: number };
        if (typeof payload.exp === 'number') {
          return payload.exp * 1000;
        }
      }
    } catch {
      // Fall back to server-provided expiry timestamp
    }
    return new Date(fallbackIso).getTime();
  }
}
