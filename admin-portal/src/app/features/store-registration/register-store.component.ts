import { ChangeDetectionStrategy, Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { StoreRegistrationService } from '../../core/services/store-registration.service';
import {
  STATUS_LABELS, StoreDocument, StoreDocumentType, StoreRegistration, StoreRegistrationRequest, StoreRegistrationStatusResponse, emptyRegistration,
} from '../../core/models/store-registration.model';
import { FieldHelpComponent } from '../../shared/components/field-help/field-help.component';
import { DocumentUploadEvent, DocumentUploaderComponent } from './document-uploader.component';
import { StoreRegistrationFormComponent } from './store-registration-form.component';
import { DOCUMENTS, documentLabel } from './store-registration.fields';

type Stage = 'loading' | 'phone' | 'code' | 'application' | 'status';

interface StoredSession { token: string; phone: string; expiresAt: string; }

const SESSION_KEY = 'qc.applicant';
const RESEND_SECONDS = 30;

/**
 * Public page where a store applies for itself. The owner first proves their mobile number with an SMS code, then fills in the
 * application (saved as they go, so they can come back), uploads documents and submits. Afterwards they can check the status.
 */
@Component({
  selector: 'app-register-store',
  standalone: true,
  imports: [RouterLink, StoreRegistrationFormComponent, DocumentUploaderComponent, FieldHelpComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="page">
      <header>
        <span class="logo">Q</span>
        <h1>Register your store</h1>
        <p>Takes about 5 minutes. Keep your PAN, bank details and documents handy. Your progress is saved, so you can come back.</p>
      </header>

      @switch (stage()) {
        @case ('loading') { <section class="card"><p>Loading…</p></section> }

        @case ('phone') {
          <section class="card">
            <h2>Verify your mobile number</h2>
            <p class="lead">We text you a 6-digit code. This proves the number is yours and lets you save and resume your application.</p>
            <form class="inline" (submit)="$event.preventDefault(); sendCode()">
              <label>Owner mobile number
                <app-field-help text="The owner's mobile number. We send a one-time code to it, and use it to contact you about the application." example="98765 43210" label="Owner mobile number" />
                <input name="phone" type="tel" autocomplete="tel" inputmode="tel" [value]="phone()" (input)="phone.set($any($event.target).value)" placeholder="98765 43210" />
              </label>
              <button type="submit" class="primary" [disabled]="busy() || !phone().trim()">{{ busy() ? 'Sending…' : 'Send code' }}</button>
            </form>
            @if (notice()) { <p class="msg" role="alert">{{ notice() }}</p> }
          </section>
        }

        @case ('code') {
          <section class="card">
            <h2>Enter the code</h2>
            <p class="lead">We sent a 6-digit code to <b>{{ phone() }}</b>. It expires in 10 minutes.</p>
            <form class="inline" (submit)="$event.preventDefault(); verify()">
              <label>6-digit code
                <app-field-help text="The 6 digits from the text message. If it has not arrived after a minute, ask for a new code." example="482913" label="Verification code" />
                <input name="code" inputmode="numeric" autocomplete="one-time-code" maxlength="8" [value]="code()" (input)="code.set($any($event.target).value)" placeholder="482913" />
              </label>
              <button type="submit" class="primary" [disabled]="busy() || !codeComplete()">{{ busy() ? 'Checking…' : 'Verify' }}</button>
            </form>
            @if (notice()) { <p class="msg" role="alert">{{ notice() }}</p> }
            <p class="row">
              <button type="button" class="link" [disabled]="busy() || countdown() > 0" (click)="sendCode()">{{ countdown() > 0 ? 'Send a new code in ' + countdown() + 's' : 'Send a new code' }}</button>
              <button type="button" class="link" (click)="startOver()">Use a different number</button>
            </p>
          </section>
        }

        @case ('application') {
          <section class="card">
            @if (application()?.status === 'NeedsInfo') {
              <div class="needs" role="status"><b>We need a little more information.</b> {{ application()?.reviewNote }}</div>
            }
            <p class="verified">✓ Mobile number verified: <b>{{ session()?.phone }}</b></p>
            <app-store-registration-form
              [initial]="formInitial()" [lockedOwnerPhone]="session()?.phone ?? null" [bankAccountOnFile]="!!application()?.bankAccountLast4" [bankLast4]="application()?.bankAccountLast4 ?? null"
              [serverErrors]="errors()" [busy]="busy()" [missingDocuments]="missingLabels()" [uploadedDocuments]="uploadedLabels()"
              submitLabel="Submit application" (autosave)="save($event)" (submitted)="submit($event)">
              <div documents>
                @if (application()) {
                  <app-document-uploader [documents]="application()!.documents" [hasGst]="!!application()!.gstNumber" [hasLicense]="!!application()!.licenseNumber"
                    [busy]="uploadBusy()" [uploadingType]="uploading()" [errors]="docErrors()" (upload)="upload($event)" (remove)="removeDoc($event)" />
                } @else { <p class="lead">Saving your details…</p> }
              </div>
            </app-store-registration-form>
          </section>
        }

        @case ('status') {
          <section class="card done" aria-live="polite">
            @if (application(); as app) {
              <h2>{{ labels[app.status] }}</h2>
              <p>Your reference code is</p>
              <p class="ref">{{ app.referenceCode }}</p>
              @switch (app.status) {
                @case ('Submitted') { <p>Thank you. We are reviewing your application and will contact you on {{ session()?.phone }}.</p> }
                @case ('Approved') { <p>Your store is approved. We will contact you with the next steps.</p> }
                @case ('Rejected') { <p>Your application was not approved.</p> @if (app.reviewNote) { <p class="note">{{ app.reviewNote }}</p> } <button type="button" class="primary" (click)="startNew()">Start a new application</button> }
              }
              <p class="small">You can check this any time with the reference code and your mobile number below.</p>
            }
          </section>
        }
      }

      <section class="card" id="status">
        <h2>Check application status</h2>
        <form class="status-form" (submit)="$event.preventDefault(); check()">
          <label>Reference code <app-field-help text="The code starting with SR- that we showed you after you applied." example="SR-ABCD2345" label="Reference code" />
            <input name="reference" [value]="reference()" (input)="reference.set($any($event.target).value)" placeholder="SR-ABCD2345" autocomplete="off" />
          </label>
          <label>Owner mobile number <app-field-help text="The owner mobile number you entered in the application. It proves the application is yours." example="98765 43210" label="Owner mobile number" />
            <input name="statusPhone" type="tel" [value]="statusPhone()" (input)="statusPhone.set($any($event.target).value)" placeholder="98765 43210" autocomplete="tel" />
          </label>
          <button type="submit" class="primary" [disabled]="!reference().trim() || !statusPhone().trim() || checking()">{{ checking() ? 'Checking…' : 'Check status' }}</button>
        </form>
        @if (statusMessage()) { <p class="msg" role="status">{{ statusMessage() }}</p> }
        @if (status(); as s) {
          <div class="result" [attr.data-status]="s.status">
            <strong>{{ labels[s.status] }}</strong>
            @if (s.reviewNote) { <p>{{ s.reviewNote }}</p> }
          </div>
        }
      </section>
      <p class="foot"><a routerLink="/login">Admin sign in</a></p>
    </main>
  `,
  styles: [`
    :host{display:block;min-height:100vh;background:linear-gradient(145deg,#2A1BFF 0%,#6A11E8 50%,#B00699 100%);font-family:'Inter',sans-serif;color:#fff}
    .page{max-width:760px;margin:0 auto;padding:32px 16px 48px;display:grid;gap:18px}
    header{text-align:center}.logo{display:inline-grid;place-items:center;width:48px;height:48px;border-radius:14px;background:#FFD400;color:#141118;font:800 24px 'Space Grotesk',sans-serif}
    h1{font:700 26px 'Space Grotesk',sans-serif;margin:12px 0 6px}header p{margin:0;color:#E9E4FF;font-size:13px}
    .card{background:rgba(20,17,24,.35);border-radius:24px;padding:22px}h2{font:700 18px 'Space Grotesk',sans-serif;margin:0 0 10px}
    .lead{margin:0 0 14px;color:#E9E4FF;font-size:13px}.small{font-size:11px;color:#E9E4FF}
    .inline,.status-form{display:grid;grid-template-columns:1fr auto;gap:12px;align-items:end}.status-form{grid-template-columns:1fr 1fr auto}
    @media (max-width:640px){.inline,.status-form{grid-template-columns:1fr}}
    label{display:flex;flex-direction:column;gap:6px;font-size:11px;font-weight:700;text-transform:uppercase;letter-spacing:.5px;color:#E9E4FF}
    input{padding:12px 14px;border:2px solid #FFD400;border-radius:14px;font:500 13px 'Inter',sans-serif;background:#EAE4FF;color:#141118;text-transform:none}
    button.primary{border:0;border-radius:999px;padding:13px 20px;background:#FFD400;color:#141118;font:800 12px 'Inter',sans-serif;cursor:pointer}button:disabled{opacity:.5;cursor:not-allowed}
    .link{background:none;border:0;color:#FFD400;font:800 11px 'Inter',sans-serif;text-decoration:underline;cursor:pointer;padding:0}.row{display:flex;gap:18px;flex-wrap:wrap;margin:14px 0 0}
    .msg{color:#FFC6E2;font-size:12px;font-weight:700}.verified{margin:0 0 14px;font-size:12px;color:#B9FFCF}
    .needs{background:#FFF1A8;color:#141118;border-radius:16px;padding:12px 16px;margin-bottom:14px;font-size:12px}
    .done .ref{font:800 28px 'Space Grotesk',sans-serif;letter-spacing:2px;color:#FFD400;margin:4px 0}.note{font-weight:700}
    .result{margin-top:14px;padding:12px 16px;border-radius:16px;background:#EAE4FF;color:#141118}
    .result[data-status=Approved]{background:#B9FFCF}.result[data-status=Rejected]{background:#FFC6E2}.result[data-status=NeedsInfo]{background:#FFF1A8}.result p{margin:6px 0 0;font-size:12px}
    .foot{text-align:center;font-size:11px}.foot a{color:#E9E4FF}
  `],
})
export class RegisterStoreComponent implements OnInit, OnDestroy {
  private readonly registrations = inject(StoreRegistrationService);
  private timer: ReturnType<typeof setInterval> | null = null;

  readonly labels = STATUS_LABELS;
  readonly stage = signal<Stage>('loading');
  readonly phone = signal('');
  readonly code = signal('');
  readonly session = signal<StoredSession | null>(null);
  readonly application = signal<StoreRegistration | null>(null);
  readonly formInitial = signal<StoreRegistrationRequest>(emptyRegistration());
  readonly busy = signal(false);
  readonly notice = signal('');
  readonly errors = signal<string[]>([]);
  readonly countdown = signal(0);
  readonly uploading = signal<StoreDocumentType | null>(null);
  readonly docErrors = signal<Partial<Record<StoreDocumentType, string>>>({});
  readonly uploadBusy = computed(() => this.uploading() !== null);
  readonly codeComplete = computed(() => this.code().replace(/\D/g, '').length === 6);

  readonly missingLabels = computed(() => {
    const app = this.application();
    return app ? app.missingDocuments.map(documentLabel) : DOCUMENTS.filter(d => d.requirement === 'always').map(d => d.label);
  });
  readonly uploadedLabels = computed(() => (this.application()?.documents ?? []).map(d => documentLabel(d.type)));

  // status lookup
  readonly reference = signal('');
  readonly statusPhone = signal('');
  readonly checking = signal(false);
  readonly status = signal<StoreRegistrationStatusResponse | null>(null);
  readonly statusMessage = signal('');

  ngOnInit(): void {
    const saved = this.readSession();
    if (saved) { this.session.set(saved); this.phone.set(saved.phone); this.loadApplication(); } else this.stage.set('phone');
  }

  ngOnDestroy(): void { this.stopTimer(); }

  // ---------- phone verification ----------

  sendCode(): void {
    this.busy.set(true);
    this.notice.set('');
    this.registrations.requestCode(this.phone().trim()).subscribe({
      next: () => { this.busy.set(false); this.code.set(''); this.stage.set('code'); this.startTimer(); },
      error: e => { this.busy.set(false); this.notice.set(e?.message ?? 'We could not send the code. Please try again.'); },
    });
  }

  verify(): void {
    this.busy.set(true);
    this.notice.set('');
    this.registrations.verifyCode(this.phone().trim(), this.code().trim()).subscribe({
      next: s => { this.busy.set(false); this.stopTimer(); this.storeSession({ token: s.token, phone: s.phone, expiresAt: s.expiresAt }); this.loadApplication(); },
      error: e => { this.busy.set(false); this.notice.set(e?.message ?? 'That code did not work. Please try again.'); },
    });
  }

  startOver(): void { this.stopTimer(); this.clearSession(); this.code.set(''); this.notice.set(''); this.stage.set('phone'); }

  // ---------- the application ----------

  private loadApplication(): void {
    const token = this.session()!.token;
    this.stage.set('loading');
    this.registrations.getApplication(token).subscribe({
      next: app => {
        this.application.set(app);
        if (app && (app.status === 'Draft' || app.status === 'NeedsInfo')) this.formInitial.set({ ...app, bankAccountNumber: null });
        else this.formInitial.set(emptyRegistration());
        this.stage.set(app && app.status !== 'Draft' && app.status !== 'NeedsInfo' ? 'status' : 'application');
      },
      error: e => this.handleError(e),
    });
  }

  /** Saves the form so far (also when the Documents step opens, because uploads need a saved application). */
  save(request: StoreRegistrationRequest): void {
    this.registrations.saveApplication(this.session()!.token, request).subscribe({
      next: app => { this.application.set(app); this.errors.set([]); },
      error: e => this.handleError(e),
    });
  }

  submit(request: StoreRegistrationRequest): void {
    const token = this.session()!.token;
    this.busy.set(true);
    this.errors.set([]);
    this.registrations.saveApplication(token, request).subscribe({
      next: () => this.registrations.submitApplication(token).subscribe({
        next: app => { this.busy.set(false); this.application.set(app); this.reference.set(app.referenceCode); this.statusPhone.set(this.session()!.phone); this.stage.set('status'); window.scrollTo({ top: 0, behavior: 'smooth' }); },
        error: e => { this.busy.set(false); this.handleError(e); },
      }),
      error: e => { this.busy.set(false); this.handleError(e); },
    });
  }

  startNew(): void { this.application.set(null); this.formInitial.set(emptyRegistration()); this.errors.set([]); this.stage.set('application'); }

  // ---------- documents ----------

  upload(event: DocumentUploadEvent): void {
    this.uploading.set(event.type);
    this.docErrors.set({});
    this.registrations.uploadApplicantDocument(this.session()!.token, event.type, event.file).subscribe({
      next: app => { this.uploading.set(null); this.application.set(app); },
      error: e => { this.uploading.set(null); this.docError(event.type, e); },
    });
  }

  removeDoc(doc: StoreDocument): void {
    this.uploading.set(doc.type);
    this.registrations.removeApplicantDocument(this.session()!.token, doc.id).subscribe({
      next: app => { this.uploading.set(null); this.application.set(app); },
      error: e => { this.uploading.set(null); this.docError(doc.type, e); },
    });
  }

  private docError(type: StoreDocumentType, e: { status?: number; message?: string }): void {
    if (e?.status === 401) { this.handleError(e); return; }
    this.docErrors.set({ [type]: e?.message ?? 'The upload failed. Please try again.' });
  }

  // ---------- status lookup ----------

  check(): void {
    this.checking.set(true);
    this.status.set(null);
    this.statusMessage.set('');
    this.registrations.checkStatus(this.reference().trim(), this.statusPhone().trim()).subscribe({
      next: s => { this.checking.set(false); this.status.set(s); },
      error: e => { this.checking.set(false); this.statusMessage.set(e?.status === 404 ? 'We could not find an application with that reference and mobile number. Check both and try again.' : (e?.message ?? 'Something went wrong. Please try again.')); },
    });
  }

  // ---------- helpers ----------

  private handleError(e: { status?: number; message?: string; details?: { errors?: string[] } }): void {
    if (e?.status === 401) {
      this.clearSession();
      this.stage.set('phone');
      this.notice.set('Your phone verification has expired. Verify your number again to continue. Your saved application will be there.');
      return;
    }
    this.errors.set(e?.details?.errors?.length ? e.details.errors : [e?.message ?? 'Something went wrong. Please try again.']);
    if (this.stage() === 'loading') this.stage.set('application');
  }

  private startTimer(): void {
    this.stopTimer();
    this.countdown.set(RESEND_SECONDS);
    this.timer = setInterval(() => { this.countdown.update(c => Math.max(0, c - 1)); if (this.countdown() === 0) this.stopTimer(); }, 1000);
  }

  private stopTimer(): void { if (this.timer) { clearInterval(this.timer); this.timer = null; } }

  private storeSession(s: StoredSession): void {
    this.session.set(s);
    try { sessionStorage.setItem(SESSION_KEY, JSON.stringify(s)); } catch { /* private mode: keep it in memory only */ }
  }

  private clearSession(): void {
    this.session.set(null);
    try { sessionStorage.removeItem(SESSION_KEY); } catch { /* ignore */ }
  }

  private readSession(): StoredSession | null {
    try {
      const raw = sessionStorage.getItem(SESSION_KEY);
      const s = raw ? JSON.parse(raw) as StoredSession : null;
      return s && new Date(s.expiresAt).getTime() > Date.now() ? s : null;
    } catch { return null; }
  }
}
