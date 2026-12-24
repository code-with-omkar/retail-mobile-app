import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { ApiService } from './api.service';
import {
  ApplicantSession, StoreDocumentType, StoreRegistration, StoreRegistrationRequest, StoreRegistrationStatus, StoreRegistrationStatusResponse,
} from '../models/store-registration.model';

const BASE = '/store-registrations';
const APPLICANT_HEADER = 'X-Applicant-Token';

/**
 * Store onboarding API. The applicant calls (phone code, own application, documents) need no sign-in and carry the session
 * token from phone verification; the admin calls need an admin sign-in.
 */
@Injectable({ providedIn: 'root' })
export class StoreRegistrationService {
  private readonly api = inject(ApiService);

  // ---------- the applicant ----------

  requestCode(phone: string): Observable<void> {
    return this.api.post<boolean>(`${BASE}/public/otp/request`, { phone }).pipe(map(() => undefined));
  }

  verifyCode(phone: string, code: string): Observable<ApplicantSession> {
    return this.api.post<ApplicantSession>(`${BASE}/public/otp/verify`, { phone, code }).pipe(map(r => r.data!));
  }

  /** The applicant's own latest application, or null when they have none yet. */
  getApplication(token: string): Observable<StoreRegistration | null> {
    return this.api.get<StoreRegistration | null>(`${BASE}/public/application`, { headers: this.header(token) }).pipe(map(r => r.data ?? null));
  }

  saveApplication(token: string, request: StoreRegistrationRequest): Observable<StoreRegistration> {
    return this.api.put<StoreRegistration>(`${BASE}/public/application`, request, this.header(token)).pipe(map(r => r.data!));
  }

  submitApplication(token: string): Observable<StoreRegistration> {
    return this.api.post<StoreRegistration>(`${BASE}/public/application/submit`, null, this.header(token)).pipe(map(r => r.data!));
  }

  uploadApplicantDocument(token: string, type: StoreDocumentType, file: File): Observable<StoreRegistration> {
    return this.api.upload<StoreRegistration>(`${BASE}/public/application/documents/${type}`, file, this.header(token)).pipe(map(r => r.data!));
  }

  removeApplicantDocument(token: string, documentId: string): Observable<StoreRegistration> {
    return this.api.delete<StoreRegistration>(`${BASE}/public/application/documents/${documentId}`, this.header(token)).pipe(map(r => r.data!));
  }

  /** Looks up an application with the reference and the owner phone. */
  checkStatus(reference: string, phone: string): Observable<StoreRegistrationStatusResponse> {
    return this.api.post<StoreRegistrationStatusResponse>(`${BASE}/public/status`, { reference, phone }).pipe(map(r => r.data!));
  }

  // ---------- administrators ----------

  list(status?: StoreRegistrationStatus): Observable<StoreRegistration[]> {
    return this.api.get<StoreRegistration[]>(BASE, { params: { status } }).pipe(map(r => r.data ?? []));
  }

  /** Admin enters an application on a store's behalf. */
  createDraft(request: StoreRegistrationRequest): Observable<StoreRegistration> {
    return this.api.post<StoreRegistration>(BASE, request).pipe(map(r => r.data!));
  }

  update(id: string, request: StoreRegistrationRequest): Observable<StoreRegistration> {
    return this.api.put<StoreRegistration>(`${BASE}/${id}`, request).pipe(map(r => r.data!));
  }

  submit(id: string): Observable<StoreRegistration> {
    return this.api.post<StoreRegistration>(`${BASE}/${id}/submit`).pipe(map(r => r.data!));
  }

  approve(id: string): Observable<StoreRegistration> {
    return this.api.post<StoreRegistration>(`${BASE}/${id}/approve`).pipe(map(r => r.data!));
  }

  requestInfo(id: string, note: string): Observable<StoreRegistration> {
    return this.api.post<StoreRegistration>(`${BASE}/${id}/request-info`, { note }).pipe(map(r => r.data!));
  }

  reject(id: string, note: string): Observable<StoreRegistration> {
    return this.api.post<StoreRegistration>(`${BASE}/${id}/reject`, { note }).pipe(map(r => r.data!));
  }

  uploadDocument(id: string, type: StoreDocumentType, file: File): Observable<StoreRegistration> {
    return this.api.upload<StoreRegistration>(`${BASE}/${id}/documents/${type}`, file).pipe(map(r => r.data!));
  }

  removeDocument(id: string, documentId: string): Observable<StoreRegistration> {
    return this.api.delete<StoreRegistration>(`${BASE}/${id}/documents/${documentId}`).pipe(map(r => r.data!));
  }

  downloadDocument(id: string, documentId: string): Observable<Blob> {
    return this.api.download(`${BASE}/${id}/documents/${documentId}/content`);
  }

  private header(token: string): Record<string, string> {
    return { [APPLICANT_HEADER]: token };
  }
}
