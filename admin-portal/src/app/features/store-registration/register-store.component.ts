import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { StoreRegistrationService } from '../../core/services/store-registration.service';
import { STATUS_LABELS, StoreRegistrationReceipt, StoreRegistrationRequest, StoreRegistrationStatusResponse } from '../../core/models/store-registration.model';
import { FieldHelpComponent } from '../../shared/components/field-help/field-help.component';
import { StoreRegistrationFormComponent } from './store-registration-form.component';

/** Public page where a store applies for itself and later checks the result with its reference code. */
@Component({
  selector: 'app-register-store',
  standalone: true,
  imports: [RouterLink, StoreRegistrationFormComponent, FieldHelpComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="page">
      <header>
        <span class="logo">Q</span>
        <h1>Register your store</h1>
        <p>Takes about 5 minutes. Keep your PAN and bank details handy. We review every application and tell you the result.</p>
      </header>

      @if (receipt(); as r) {
        <section class="card done" aria-live="polite">
          <h2>Application received</h2>
          <p>Your reference code is</p>
          <p class="ref">{{ r.referenceCode }}</p>
          <p>Save it. With this code and the owner mobile number you gave, you can check your status any time below.</p>
        </section>
      } @else {
        <section class="card">
          <app-store-registration-form [serverErrors]="errors()" [busy]="busy()" submitLabel="Submit application" (submitted)="apply($event)" />
        </section>
      }

      <section class="card" id="status">
        <h2>Check application status</h2>
        <form class="status-form" (submit)="$event.preventDefault(); check()">
          <label>Reference code <app-field-help text="The code starting with SR- that we showed you after you applied." example="SR-ABCD2345" label="Reference code" />
            <input name="reference" [value]="reference()" (input)="reference.set($any($event.target).value)" placeholder="SR-ABCD2345" autocomplete="off" />
          </label>
          <label>Owner mobile number <app-field-help text="The owner mobile number you entered in the application. It proves the application is yours." example="98765 43210" label="Owner mobile number" />
            <input name="phone" type="tel" [value]="phone()" (input)="phone.set($any($event.target).value)" placeholder="98765 43210" autocomplete="tel" />
          </label>
          <button type="submit" [disabled]="!reference().trim() || !phone().trim() || checking()">{{ checking() ? 'Checking…' : 'Check status' }}</button>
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
    .done .ref{font:800 28px 'Space Grotesk',sans-serif;letter-spacing:2px;color:#FFD400;margin:4px 0}
    .status-form{display:grid;grid-template-columns:1fr 1fr auto;gap:12px;align-items:end}@media (max-width:640px){.status-form{grid-template-columns:1fr}}
    label{display:flex;flex-direction:column;gap:6px;font-size:11px;font-weight:700;text-transform:uppercase;letter-spacing:.5px;color:#E9E4FF}
    input{padding:12px 14px;border:2px solid #FFD400;border-radius:14px;font:500 13px 'Inter',sans-serif;background:#EAE4FF;color:#141118;text-transform:none}
    button[type=submit]{border:0;border-radius:999px;padding:13px 20px;background:#FFD400;color:#141118;font:800 12px 'Inter',sans-serif;cursor:pointer}button:disabled{opacity:.5;cursor:not-allowed}
    .msg{color:#FFC6E2;font-size:12px;font-weight:700}.result{margin-top:14px;padding:12px 16px;border-radius:16px;background:#EAE4FF;color:#141118}
    .result[data-status=Approved]{background:#B9FFCF}.result[data-status=Rejected]{background:#FFC6E2}.result[data-status=NeedsInfo]{background:#FFF1A8}.result p{margin:6px 0 0;font-size:12px}
    .foot{text-align:center;font-size:11px}.foot a{color:#E9E4FF}
  `],
})
export class RegisterStoreComponent {
  private readonly registrations = inject(StoreRegistrationService);
  readonly labels = STATUS_LABELS;
  readonly receipt = signal<StoreRegistrationReceipt | null>(null);
  readonly errors = signal<string[]>([]);
  readonly busy = signal(false);
  readonly reference = signal('');
  readonly phone = signal('');
  readonly checking = signal(false);
  readonly status = signal<StoreRegistrationStatusResponse | null>(null);
  readonly statusMessage = signal('');

  apply(request: StoreRegistrationRequest): void {
    this.busy.set(true);
    this.errors.set([]);
    this.registrations.apply(request).subscribe({
      next: receipt => { this.busy.set(false); this.receipt.set(receipt); this.reference.set(receipt.referenceCode); window.scrollTo({ top: 0, behavior: 'smooth' }); },
      error: e => { this.busy.set(false); this.errors.set(e?.details?.errors?.length ? e.details.errors : [e?.message ?? 'We could not submit your application. Please try again.']); },
    });
  }

  check(): void {
    this.checking.set(true);
    this.status.set(null);
    this.statusMessage.set('');
    this.registrations.checkStatus(this.reference().trim(), this.phone().trim()).subscribe({
      next: s => { this.checking.set(false); this.status.set(s); },
      error: e => { this.checking.set(false); this.statusMessage.set(e?.status === 404 ? 'We could not find an application with that reference and mobile number. Check both and try again.' : (e?.message ?? 'Something went wrong. Please try again.')); },
    });
  }
}
