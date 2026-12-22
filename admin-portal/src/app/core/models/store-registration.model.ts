export type StoreRegistrationStatus = 'Draft' | 'Submitted' | 'NeedsInfo' | 'Approved' | 'Rejected';
export type StoreRegistrationSource = 'Self' | 'Admin';

/** The application form. Mirrors the API request; every field is optional on a draft. */
export interface StoreRegistrationRequest {
  storeName: string | null;
  address: string | null;
  latitude: number | null;
  longitude: number | null;
  serviceRadiusKm: number | null;
  storePhone: string | null;
  ownerName: string | null;
  ownerPhone: string | null;
  ownerEmail: string | null;
  pan: string | null;
  gstNumber: string | null;
  licenseNumber: string | null;
  bankAccountHolder: string | null;
  bankAccountNumber: string | null;
  bankIfsc: string | null;
}

/** What an admin sees. The full bank account number is never returned. */
export interface StoreRegistration extends Omit<StoreRegistrationRequest, 'bankAccountNumber'> {
  id: string;
  referenceCode: string;
  source: StoreRegistrationSource;
  status: StoreRegistrationStatus;
  bankAccountLast4: string | null;
  registeredByUserId: string | null;
  submittedAt: string | null;
  reviewedAt: string | null;
  reviewNote: string | null;
  storeId: string | null;
  createdAt: string;
}

export interface StoreRegistrationReceipt {
  referenceCode: string;
  status: StoreRegistrationStatus;
}

export interface StoreRegistrationStatusResponse {
  referenceCode: string;
  status: StoreRegistrationStatus;
  submittedAt: string | null;
  reviewNote: string | null;
}

export const STATUS_LABELS: Record<StoreRegistrationStatus, string> = {
  Draft: 'Draft',
  Submitted: 'Under review',
  NeedsInfo: 'More information needed',
  Approved: 'Approved',
  Rejected: 'Rejected',
};

export function emptyRegistration(): StoreRegistrationRequest {
  return {
    storeName: null, address: null, latitude: null, longitude: null, serviceRadiusKm: 5, storePhone: null,
    ownerName: null, ownerPhone: null, ownerEmail: null, pan: null, gstNumber: null, licenseNumber: null,
    bankAccountHolder: null, bankAccountNumber: null, bankIfsc: null,
  };
}
