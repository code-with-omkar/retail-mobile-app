import { ChangeDetectionStrategy, Component, EventEmitter, Input, OnInit, Output, computed, signal } from '@angular/core';
import { StoreRegistrationRequest, emptyRegistration } from '../../core/models/store-registration.model';
import { FieldHelpComponent } from '../../shared/components/field-help/field-help.component';
import { FIELDS, FieldSpec, LOCATION_HELP, STEPS, StepId, normalizeValue, validateField, validateLocation } from './store-registration.fields';

/**
 * The store application as a short step-by-step form, shared by the public "register your store" page and the admin
 * "register on behalf" screen. Every field has a help bubble; mistakes are explained next to the field before the
 * user moves on. The parent decides what saving and submitting do.
 */
@Component({
  selector: 'app-store-registration-form',
  standalone: true,
  imports: [FieldHelpComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <ol class="steps" aria-label="Registration steps">
      @for (s of steps; track s.id; let i = $index) {
        <li [class.current]="i === stepIndex()" [class.done]="i < stepIndex()">
          <button type="button" (click)="goTo(i)" [disabled]="i > furthest()" [attr.aria-current]="i === stepIndex() ? 'step' : null">
            <span class="num">{{ i < stepIndex() ? '✓' : i + 1 }}</span><span class="name">{{ s.title }}</span>
          </button>
        </li>
      }
      <li [class.current]="onReview()" [class.done]="false">
        <button type="button" (click)="goTo(steps.length)" [disabled]="furthest() < steps.length"><span class="num">{{ steps.length + 1 }}</span><span class="name">Review</span></button>
      </li>
    </ol>

    @if (serverErrors.length) {
      <div class="alert" role="alert"><strong>Please fix the following:</strong><ul>@for (e of serverErrors; track e) { <li>{{ e }}</li> }</ul></div>
    }

    <form (submit)="$event.preventDefault()" novalidate>
      @if (!onReview()) {
        <h2>{{ step().title }}</h2>
        <p class="intro">{{ step().intro }}</p>
        <div class="grid" [hidden]="stepId() === 'documents'">
          @for (f of stepFields(); track f.key) {
            <div class="field" [class.wide]="f.wide" [class.invalid]="!!error(f)">
              <label [for]="'f-' + f.key">{{ f.label }} @if (f.required) { <span class="req" aria-hidden="true">*</span> }
                <app-field-help [text]="f.help" [example]="f.example" [label]="f.label" />
              </label>
              <input [id]="'f-' + f.key" [type]="f.type ?? 'text'" [attr.inputmode]="f.type === 'number' ? 'decimal' : null" [attr.autocomplete]="f.autocomplete ?? null"
 [readonly]="isLocked(f)" [value]="values()[f.key] ?? ''" [placeholder]="f.example ?? ''" [attr.aria-invalid]="!!error(f)" [attr.aria-describedby]="'e-' + f.key"
                     [attr.step]="f.type === 'number' ? '0.5' : null"
                     (input)="set(f, $any($event.target).value)" (blur)="touch(f.key)" />
              <small class="error" [id]="'e-' + f.key" aria-live="polite">{{ error(f) }}</small>
              @if (isLocked(f)) { <small class="hint">✓ Verified by SMS. To use a different number, start again.</small> }
              @if (f.key === 'bankAccountNumber' && bankAccountOnFile) { <small class="hint">Account ending {{ bankLast4 }} is already saved. Leave blank to keep it.</small> }
            </div>
          }
          @if (stepId() === 'store') {
            <div class="field wide location" [class.invalid]="!!locationError()">
              <span class="label">Store location <span class="req" aria-hidden="true">*</span> <app-field-help [text]="locationHelp" label="Store location" /></span>
              <div class="loc-row">
                <input aria-label="Latitude" inputmode="decimal" placeholder="Latitude e.g. 18.5204" [value]="lat()" (input)="lat.set($any($event.target).value); touch('location')" />
                <input aria-label="Longitude" inputmode="decimal" placeholder="Longitude e.g. 73.8567" [value]="lng()" (input)="lng.set($any($event.target).value); touch('location')" />
                <button type="button" class="secondary" (click)="useMyLocation()">Use my current location</button>
              </div>
              <small class="error" aria-live="polite">{{ locationError() }}</small>
              @if (geoMessage()) { <small class="hint">{{ geoMessage() }}</small> }
            </div>
          }
        </div>
        @if (stepId() === 'documents') {
          <ng-content select="[documents]" />
          @if (docsError()) { <p class="error" role="alert">{{ docsError() }}</p> }
        }
      } @else {
        <h2>Review and submit</h2>
        <p class="intro">Check your details. You can go back to any step to change them.</p>
        @for (s of steps; track s.id; let i = $index) {
          <section class="review">
            <header><h3>{{ s.title }}</h3><button type="button" class="link" (click)="goTo(i)">Edit</button></header>
            <dl>
              @for (f of fieldsFor(s.id); track f.key) { <dt>{{ f.label.replace(' (optional)', '') }}</dt><dd>{{ display(f) }}</dd> }
              @if (s.id === 'store') { <dt>Location</dt><dd>{{ lat() }}, {{ lng() }}</dd> }
              @if (s.id === 'documents') { <dt>Uploaded</dt><dd>{{ uploadedDocuments.length ? uploadedDocuments.join(', ') : '—' }}</dd>
                @if (missingDocuments.length) { <dt>Still needed</dt><dd class="warn">{{ missingDocuments.join(', ') }}</dd> } }
            </dl>
          </section>
        }
        <ng-content select="[review-extra]" />
      }

      <div class="actions">
        @if (stepIndex() > 0 || onReview()) { <button type="button" class="secondary" (click)="back()">Back</button> }
        @if (allowDraft) { <button type="button" class="secondary" [disabled]="busy" (click)="emitDraft()">Save draft</button> }
        <span class="spacer"></span>
        @if (!onReview()) { <button type="button" class="primary" (click)="next()">Next</button> }
        @else { <button type="button" class="primary" [disabled]="busy" (click)="emitSubmit()">{{ busy ? 'Please wait…' : submitLabel }}</button> }
      </div>
    </form>
  `,
  styles: [`
    :host{display:block;font-family:'Inter',sans-serif;color:#fff}
    .steps{display:flex;gap:6px;list-style:none;margin:0 0 20px;padding:0;overflow-x:auto}
    .steps li{flex:1;min-width:84px}
    .steps button{width:100%;display:flex;align-items:center;gap:8px;background:rgba(255,255,255,.1);border:0;border-radius:999px;padding:8px 12px;color:#E9E4FF;font:700 11px 'Inter',sans-serif;cursor:pointer}
    .steps button:disabled{opacity:.45;cursor:not-allowed}
    .steps .num{display:grid;place-items:center;width:20px;height:20px;border-radius:50%;background:rgba(255,255,255,.25);font-size:10px}
    .steps .current button{background:#FFD400;color:#141118}.steps .current .num{background:#141118;color:#FFD400}
    .steps .done .num{background:#02F34C;color:#141118}
    h2{font-family:'Space Grotesk',sans-serif;font-size:22px;margin:0 0 4px}.intro{margin:0 0 18px;color:#E9E4FF;font-size:12px}
    .grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:16px}.grid[hidden]{display:none}.wide{grid-column:1/-1}
    @media (max-width:640px){.grid{grid-template-columns:1fr}}
    .field{display:flex;flex-direction:column;gap:6px}
    label,.label{font-size:11px;font-weight:700;color:#E9E4FF;text-transform:uppercase;letter-spacing:.5px;display:flex;align-items:center;gap:6px}
    .req{color:#FFD400}
    input{padding:12px 14px;border:2px solid #FFD400;border-radius:14px;font:500 13px 'Inter',sans-serif;background:#EAE4FF;color:#141118;min-width:0}
    input:focus{outline:none;box-shadow:0 0 0 3px rgba(255,212,0,.3)}
    .invalid input{border-color:#FB1A8E}
    .error{color:#FFC6E2;font-size:11px;font-weight:700;min-height:14px}.hint{color:#E9E4FF;font-size:11px}
    .loc-row{display:grid;grid-template-columns:1fr 1fr auto;gap:10px}@media (max-width:640px){.loc-row{grid-template-columns:1fr}}
    button.primary,button.secondary{border:0;border-radius:999px;padding:12px 20px;font:800 12px 'Inter',sans-serif;cursor:pointer}
    button.primary{background:#FFD400;color:#141118}button.secondary{background:#EAE4FF;color:#141118}
    button:disabled{opacity:.55;cursor:not-allowed}
    .actions{display:flex;gap:10px;align-items:center;margin-top:24px;flex-wrap:wrap}.spacer{flex:1}
    .alert{background:#FFC6E2;color:#141118;border-radius:16px;padding:12px 16px;margin-bottom:16px;font-size:12px}.alert ul{margin:6px 0 0;padding-left:18px}
    .review{background:rgba(255,255,255,.1);border-radius:18px;padding:14px 16px;margin-bottom:12px}
    .review header{display:flex;justify-content:space-between;align-items:center}.review h3{margin:0;font-size:13px}
    .link{background:none;border:0;color:#FFD400;font:800 11px 'Inter',sans-serif;cursor:pointer;text-decoration:underline}
    .warn{color:#FFC6E2}
    dl{display:grid;grid-template-columns:minmax(120px,40%) 1fr;gap:6px 12px;margin:10px 0 0;font-size:12px}dt{color:#E9E4FF}dd{margin:0;font-weight:700;word-break:break-word}
  `],
})
export class StoreRegistrationFormComponent implements OnInit {
  @Input() initial: StoreRegistrationRequest = emptyRegistration();
  /** True when the application already has a bank account saved that the form does not know. */
  @Input() bankAccountOnFile = false;
  @Input() bankLast4: string | null = null;
  @Input() submitLabel = 'Submit application';
  @Input() allowDraft = false;
  @Input() busy = false;
  @Input() serverErrors: string[] = [];

  /** Public applicants: their SMS-verified phone. It fills the owner phone and cannot be edited. */
  @Input() lockedOwnerPhone: string | null = null;

  /** Labels of required documents not uploaded yet; they block moving past the Documents step. */
  @Input() missingDocuments: string[] = [];

  /** Labels of the documents already uploaded, for the review step. */
  @Input() uploadedDocuments: string[] = [];

  /** Fired when the user reaches the Documents step so the parent can save the draft first (uploads need a saved application). */
  @Output() autosave = new EventEmitter<StoreRegistrationRequest>();
  @Output() draft = new EventEmitter<StoreRegistrationRequest>();
  @Output() submitted = new EventEmitter<StoreRegistrationRequest>();

  readonly steps = STEPS;
  readonly locationHelp = LOCATION_HELP;
  readonly stepIndex = signal(0);
  readonly furthest = signal(0);
  readonly values = signal<Record<string, string>>({});
  readonly lat = signal('');
  readonly lng = signal('');
  readonly touched = signal<Set<string>>(new Set());
  readonly geoMessage = signal('');
  readonly docsError = signal('');

  readonly onReview = computed(() => this.stepIndex() >= STEPS.length);
  readonly step = computed(() => STEPS[Math.min(this.stepIndex(), STEPS.length - 1)]);
  readonly stepId = computed<StepId>(() => this.step().id);
  readonly stepFields = computed(() => this.fieldsFor(this.stepId()));
  readonly locationError = computed(() => (this.touched().has('location') ? validateLocation(this.parse(this.lat()), this.parse(this.lng())) : null));

  ngOnInit(): void {
    const v: Record<string, string> = {};
    for (const f of FIELDS) v[f.key] = String((this.initial as unknown as Record<string, unknown>)[f.key] ?? '');
    this.values.set(v);
    if (this.lockedOwnerPhone) v['ownerPhone'] = this.lockedOwnerPhone;
    this.lat.set(this.initial.latitude?.toString() ?? '');
    this.lng.set(this.initial.longitude?.toString() ?? '');
  }

  fieldsFor(step: StepId): FieldSpec[] { return FIELDS.filter(f => f.step === step); }

  set(field: FieldSpec, value: string): void { this.values.update(v => ({ ...v, [field.key]: value })); }

  touch(key: string): void { this.touched.update(t => new Set(t).add(key)); }

  error(field: FieldSpec): string | null {
    return this.touched().has(field.key) ? validateField(field, this.values()[field.key], { bankAccountOnFile: this.bankAccountOnFile }) : null;
  }

  display(field: FieldSpec): string {
    const value = normalizeValue(field, this.values()[field.key]);
    if (!value) return '—';
    if (field.key === 'bankAccountNumber') return '•••• ' + value.slice(-4);
    return value;
  }

  isLocked(field: FieldSpec): boolean { return field.key === 'ownerPhone' && !!this.lockedOwnerPhone; }

  next(): void {
    if (!this.validateStep(this.stepId())) return;
    if (this.stepId() === 'documents') {
      if (this.missingDocuments.length) { this.docsError.set(`Still needed: ${this.missingDocuments.join(', ')}.`); return; }
      this.docsError.set('');
    }
    if (this.stepId() === 'bank') this.autosave.emit(this.toRequest());
    const i = this.stepIndex() + 1;
    this.stepIndex.set(i);
    this.furthest.update(f => Math.max(f, i));
  }

  back(): void { this.stepIndex.update(i => Math.max(0, i - 1)); }

  goTo(i: number): void { if (i <= this.furthest()) this.stepIndex.set(i); }

  useMyLocation(): void {
    if (!('geolocation' in navigator)) { this.geoMessage.set('Location is not available on this device. Enter it by hand.'); return; }
    this.geoMessage.set('Finding your location…');
    navigator.geolocation.getCurrentPosition(
      p => { this.lat.set(p.coords.latitude.toFixed(6)); this.lng.set(p.coords.longitude.toFixed(6)); this.touch('location'); this.geoMessage.set('Location set. Check it looks right.'); },
      () => this.geoMessage.set('We could not get your location. Allow location access or enter it by hand.'),
      { enableHighAccuracy: true, timeout: 10000 });
  }

  emitDraft(): void { this.draft.emit(this.toRequest()); }

  emitSubmit(): void {
    for (const s of STEPS) {
      if (!this.validateStep(s.id)) { this.stepIndex.set(STEPS.findIndex(x => x.id === s.id)); return; }
    }
    if (this.missingDocuments.length) {
      this.docsError.set(`Still needed: ${this.missingDocuments.join(', ')}.`);
      this.stepIndex.set(STEPS.findIndex(x => x.id === 'documents'));
      return;
    }
    this.submitted.emit(this.toRequest());
  }

  private validateStep(step: StepId): boolean {
    const fields = this.fieldsFor(step);
    this.touched.update(t => { const n = new Set(t); fields.forEach(f => n.add(f.key)); if (step === 'store') n.add('location'); return n; });
    const fieldsOk = fields.every(f => !validateField(f, this.values()[f.key], { bankAccountOnFile: this.bankAccountOnFile }));
    const locationOk = step !== 'store' || !validateLocation(this.parse(this.lat()), this.parse(this.lng()));
    return fieldsOk && locationOk;
  }

  private parse(text: string): number | null {
    const trimmed = text.trim();
    if (!trimmed) return null;
    const n = Number(trimmed);
    return Number.isFinite(n) ? n : NaN;
  }

  private toRequest(): StoreRegistrationRequest {
    const text = (key: FieldSpec['key']) => {
      const f = FIELDS.find(x => x.key === key)!;
      return normalizeValue(f, this.values()[key]) || null;
    };
    const radius = text('serviceRadiusKm');
    const lat = this.parse(this.lat());
    const lng = this.parse(this.lng());
    return {
      storeName: text('storeName'), address: text('address'),
      latitude: lat === null || Number.isNaN(lat) ? null : lat, longitude: lng === null || Number.isNaN(lng) ? null : lng,
      serviceRadiusKm: radius === null ? null : Number(radius), storePhone: text('storePhone'),
      ownerName: text('ownerName'), ownerPhone: text('ownerPhone'), ownerEmail: text('ownerEmail'),
      pan: text('pan'), gstNumber: text('gstNumber'), licenseNumber: text('licenseNumber'),
      bankAccountHolder: text('bankAccountHolder'), bankAccountNumber: text('bankAccountNumber'), bankIfsc: text('bankIfsc'),
    };
  }
}
