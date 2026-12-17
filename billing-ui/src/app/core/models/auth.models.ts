export interface LoginRequest {
  email: string;
  password: string;
}

export interface LoginResponse {
  token: string;
  expiry: string;
  email: string;
  role: string;
}

export interface CurrentUser {
  email: string;
  role: string;
}

export interface AuthSession {
  token: string;
  expiryMs: number;
  email: string;
  role: string;
}
