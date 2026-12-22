import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { ApiService } from './api.service';
import {
  StoreRegistration, StoreRegistrationReceipt, StoreRegistrationRequest, StoreRegistrationStatus, StoreRegistrationStatusResponse,
} from '../models/store-registration.model';

const BASE = '/store-registrations';

/** Store onboarding API: anonymous apply/status calls plus the admin draft, review and decision calls. */
@Injectable({ providedIn: 'root' })
export class StoreRegistrationService {
  private readonly api = inject(ApiService);

  /** A store applies for itself (no sign-in). */
  apply(request: StoreRegistrationRequest): Observable<StoreRegistrationReceipt> {
    return this.api.post<StoreRegistrationReceipt>(`${BASE}/public`, request).pipe(map(r => r.data!));
  }

  /** Looks up an application with the reference and the owner phone. */
  checkStatus(reference: string, phone: string): Observable<StoreRegistrationStatusResponse> {
    return this.api.post<StoreRegistrationStatusResponse>(`${BASE}/public/status`, { reference, phone }).pipe(map(r => r.data!));
  }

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
}
