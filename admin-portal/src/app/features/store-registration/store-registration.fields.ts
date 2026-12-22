import { StoreDocumentType, StoreRegistrationRequest } from '../../core/models/store-registration.model';

export type StepId = 'owner' | 'store' | 'business' | 'bank' | 'documents';

/**
 * One place for every field's label, tooltip, example and format rule, so the help text stays consistent and is easy to
 * translate. `help` says what the field is for and why we ask; `example` and `format` show what a good answer looks like.
 */
export interface FieldSpec {
  key: Exclude<keyof StoreRegistrationRequest, 'latitude' | 'longitude'>;
  label: string;
  help: string;
  example?: string;
  required: boolean;
  type?: 'text' | 'tel' | 'email' | 'number';
  /** Pattern the value must match after upper-casing/trimming; mirrors the API validators. */
  pattern?: RegExp;
  patternMessage?: string;
  autocomplete?: string;
  upper?: boolean;
  wide?: boolean;
  step: StepId;
}

export const STEPS: { id: StepId; title: string; intro: string }[] = [
  { id: 'owner', title: 'Owner', intro: 'Who runs the store? We use these details to verify and contact you.' },
  { id: 'store', title: 'Store & location', intro: 'How customers will find and reach your store.' },
  { id: 'business', title: 'Business details', intro: 'Tax and licence details. Keep your documents handy to copy the numbers.' },
  { id: 'bank', title: 'Bank & payouts', intro: 'Where we send your sales payouts.' },
  { id: 'documents', title: 'Documents', intro: 'Upload a clear photo or PDF of each document. We check them against the details you entered.' },
];

export const FIELDS: FieldSpec[] = [
  { key: 'ownerName', step: 'owner', label: 'Owner full name', required: true, example: 'Asha Patil', autocomplete: 'name',
    help: 'Your name exactly as on your government ID. We verify it against your PAN and bank account.' },
  { key: 'ownerPhone', step: 'owner', label: 'Owner mobile number', required: true, type: 'tel', example: '98765 43210', autocomplete: 'tel',
    pattern: /^\+?[0-9]{10,15}$/, patternMessage: 'Enter 10 to 15 digits.',
    help: 'We call or message this number about your application. You also use it with your reference code to check the status.' },
  { key: 'ownerEmail', step: 'owner', label: 'Owner email (optional)', required: false, type: 'email', example: 'asha@example.com', autocomplete: 'email',
    pattern: /^[^\s@]+@[^\s@]+\.[^\s@]+$/, patternMessage: 'Enter a valid email address.',
    help: 'Optional. We send approval updates here. Leave it blank if you do not use email.' },

  { key: 'storeName', step: 'store', label: 'Store name', required: true, example: 'Sai Kirana Store',
    help: 'The name customers see in the app. Use the name on your shop board.' },
  { key: 'address', step: 'store', label: 'Store address', required: true, wide: true, example: '12 Market Road, Shivajinagar, Pune 411005',
    help: 'The full address of your shop. Include the area and PIN code so delivery partners can find you.' },
  { key: 'storePhone', step: 'store', label: 'Store phone (optional)', required: false, type: 'tel', example: '020 2555 0100',
    pattern: /^\+?[0-9]{10,15}$/, patternMessage: 'Enter 10 to 15 digits.',
    help: 'The number customers call about an order. If you leave it blank we use the owner number.' },
  { key: 'serviceRadiusKm', step: 'store', label: 'Delivery radius (km)', required: true, type: 'number', example: '5',
    help: 'How far from your shop you deliver. Start small, around 3 to 5 km, so orders arrive fast. You can change it later.' },

  { key: 'pan', step: 'business', label: 'PAN', required: true, upper: true, example: 'ABCDE1234F', autocomplete: 'off',
    pattern: /^[A-Z]{5}[0-9]{4}[A-Z]$/, patternMessage: 'PAN has 10 characters, like ABCDE1234F.',
    help: 'The 10-character PAN of the business or its owner: 5 letters, 4 digits, 1 letter. We need it for tax records and payouts.' },
  { key: 'gstNumber', step: 'business', label: 'GST number (optional)', required: false, upper: true, example: '27ABCDE1234F1Z5', autocomplete: 'off',
    pattern: /^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$/, patternMessage: 'GST number has 15 characters, like 27ABCDE1234F1Z5.',
    help: 'Only if your business is registered for GST (15 characters). If you are not registered, leave this blank.' },
  { key: 'licenseNumber', step: 'business', label: 'FSSAI or shop licence no. (optional)', required: false, example: '11224999000123',
    help: 'Required by law if you sell food items (FSSAI). Otherwise enter your shop or trade licence number if you have one.' },

  { key: 'bankAccountHolder', step: 'bank', label: 'Account holder name', required: true, example: 'Asha Patil',
    help: 'The name on the bank account. It should match your PAN or business name, or the payout can be delayed.' },
  { key: 'bankAccountNumber', step: 'bank', label: 'Bank account number', required: true, example: '123456789012', autocomplete: 'off',
    pattern: /^[0-9]{9,18}$/, patternMessage: 'Account number has 9 to 18 digits.',
    help: 'Digits only, 9 to 18 of them. Copy it from your passbook or cancelled cheque. We store it encrypted and only ever show the last 4 digits.' },
  { key: 'bankIfsc', step: 'bank', label: 'IFSC code', required: true, upper: true, example: 'HDFC0001234', autocomplete: 'off',
    pattern: /^[A-Z]{4}0[A-Z0-9]{6}$/, patternMessage: 'IFSC has 11 characters, like HDFC0001234.',
    help: 'Identifies your bank branch: 4 letters, a zero, then 6 letters or digits. It is printed on your cheque book and passbook.' },
];

export const LOCATION_HELP = 'Tap "Use my current location" while you are at the shop, or enter the latitude and longitude from a maps app. It decides which customers can see your store.';

/** Strips spaces/dashes and upper-cases where the field expects it, the same way the API will. */
export function normalizeValue(field: FieldSpec, raw: string | null | undefined): string {
  let value = (raw ?? '').toString().trim();
  if (field.key === 'ownerPhone' || field.key === 'storePhone' || field.key === 'bankAccountNumber') value = value.replace(/[\s\-()]/g, '');
  if (field.upper) value = value.replace(/\s/g, '').toUpperCase();
  return value;
}

/** Validates one field. Returns the message to show, or null when fine. */
export function validateField(field: FieldSpec, raw: string | null | undefined, options: { bankAccountOnFile?: boolean } = {}): string | null {
  const value = normalizeValue(field, raw);
  if (!value) {
    if (field.key === 'bankAccountNumber' && options.bankAccountOnFile) return null;
    return field.required ? `${field.label.replace(' (optional)', '')} is required.` : null;
  }
  if (field.key === 'serviceRadiusKm') {
    const km = Number(value);
    return Number.isFinite(km) && km >= 0.5 && km <= 50 ? null : 'Enter a radius between 0.5 and 50 km.';
  }
  if (field.pattern && !field.pattern.test(value)) return field.patternMessage ?? 'This value looks wrong.';
  return null;
}

export function validateLocation(latitude: number | null, longitude: number | null): string | null {
  if (latitude === null || longitude === null || Number.isNaN(latitude) || Number.isNaN(longitude)) return 'Set the store location.';
  if (latitude < -90 || latitude > 90 || longitude < -180 || longitude > 180) return 'Latitude must be -90 to 90 and longitude -180 to 180.';
  return null;
}

// ---------- documents ----------

export const MAX_FILE_BYTES = 5 * 1024 * 1024;
export const FILE_ACCEPT = '.pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png';

export interface DocumentSpec {
  type: StoreDocumentType;
  label: string;
  help: string;
  /** always: every store. gst / license: only when that number was entered. optional: never blocks submission. */
  requirement: 'always' | 'gst' | 'license' | 'optional';
  imageOnly?: boolean;
}

export const DOCUMENTS: DocumentSpec[] = [
  { type: 'PanCard', label: 'PAN card', requirement: 'always',
    help: 'A clear photo or scan of the PAN card for the PAN you entered. All four corners and the number must be readable.' },
  { type: 'OwnerIdProof', label: 'Owner ID proof', requirement: 'always',
    help: 'Aadhaar, passport, voter ID or driving licence of the owner. It must show the name you entered.' },
  { type: 'CancelledCheque', label: 'Cancelled cheque or bank proof', requirement: 'always',
    help: 'A cancelled cheque, or the first page of the passbook, showing the account holder name and account number. It confirms where payouts go.' },
  { type: 'GstCertificate', label: 'GST certificate', requirement: 'gst',
    help: 'Needed because you entered a GST number. Upload the GST registration certificate.' },
  { type: 'LicenseCertificate', label: 'FSSAI or shop licence', requirement: 'license',
    help: 'Needed because you entered a licence number. Upload the FSSAI certificate (food) or shop and establishment licence.' },
  { type: 'StorePhoto', label: 'Store photo (optional)', requirement: 'optional', imageOnly: true,
    help: 'A photo of your shop front with the name board. It helps us approve faster. JPG or PNG.' },
];

export function isRequired(spec: DocumentSpec, hasGst: boolean, hasLicense: boolean): boolean {
  return spec.requirement === 'always' || (spec.requirement === 'gst' && hasGst) || (spec.requirement === 'license' && hasLicense);
}

export function documentLabel(type: StoreDocumentType): string {
  return DOCUMENTS.find(d => d.type === type)?.label.replace(' (optional)', '') ?? type;
}

/** Quick checks before upload so the user gets an instant message. The server checks the real file content again. */
export function checkFile(file: File, spec: DocumentSpec): string | null {
  if (file.size === 0) return 'That file is empty.';
  if (file.size > MAX_FILE_BYTES) return `That file is ${(file.size / 1048576).toFixed(1)} MB. The limit is 5 MB.`;
  const name = file.name.toLowerCase();
  const image = /\.(jpe?g|png)$/.test(name) || file.type === 'image/jpeg' || file.type === 'image/png';
  const pdf = name.endsWith('.pdf') || file.type === 'application/pdf';
  if (spec.imageOnly ? !image : !(image || pdf)) return spec.imageOnly ? 'Use a JPG or PNG image.' : 'Use a PDF, JPG or PNG file.';
  return null;
}

export function formatSize(bytes: number): string {
  return bytes >= 1048576 ? `${(bytes / 1048576).toFixed(1)} MB` : `${Math.max(1, Math.round(bytes / 1024))} KB`;
}
