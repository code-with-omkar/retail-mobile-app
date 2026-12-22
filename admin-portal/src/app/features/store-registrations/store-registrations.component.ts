import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { StoreRegistrationService } from '../../core/services/store-registration.service';
import { STATUS_LABELS, StoreRegistration, StoreRegistrationRequest, StoreRegistrationStatus, emptyRegistration } from '../../core/models/store-registration.model';
import { ToastService } from '../../shared/services/toast.service';
import { StoreRegistrationFormComponent } from '../store-registration/store-registration-form.component';

type Mode = 'list' | 'form';

/** Admin screen: register a store on its behalf, and review applications (approve, ask for more information, reject). */
@Component({
  selector: 'app-store-registrations',
  standalone: true,
  imports: [DatePipe, StoreRegistrationFormComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="page">
      <header class="top">
        <div><h2>Store registrations</h2><p class="muted">Applications from stores, and stores you register on their behalf.</p></div>
        @if (mode() === 'list') { <button class="primary" (click)="startNew()">Register a store</button> }
        @else { <button class="secondary" (click)="backToList()">Back to list</button> }
      </header>

      @if (mode() === 'form') {
        <div class="panel">
          @if (editing(); as e) { <p class="muted">Editing <b>{{ e.referenceCode }}</b>@if (e.reviewNote) { · Reviewer note: {{ e.reviewNote }} }</p> }
          @else { <p class="muted">You are registering a store on its behalf. Share the reference code with the owner afterwards.</p> }
          <app-store-registration-form [initial]="formInitial()" [bankAccountOnFile]="!!editing()?.bankAccountLast4" [bankLast4]="editing()?.bankAccountLast4 ?? null"
            [allowDraft]="true" [busy]="busy()" [serverErrors]="errors()" submitLabel="Submit for review" (draft)="save($event, false)" (submitted)="save($event, true)" />
        </div>
      } @else {
        <div class="filters" role="tablist">
          @for (f of filters; track f.label) {
            <button role="tab" [attr.aria-selected]="filter() === f.value" [class.on]="filter() === f.value" (click)="setFilter(f.value)">{{ f.label }}</button>
          }
        </div>
        @if (loading()) { <p class="muted">Loading…</p> }
        @if (error()) { <p class="error">{{ error() }}</p> }
        @if (!loading() && !error() && items().length === 0) { <p class="muted">No applications here yet.</p> }
        <div class="list">
          @for (r of items(); track r.id) {
            <article [attr.data-status]="r.status">
              <div class="row1">
                <div><strong>{{ r.storeName || '(unnamed store)' }}</strong><span class="ref">{{ r.referenceCode }}</span></div>
                <span class="pill">{{ labels[r.status] }}</span>
              </div>
              <p class="meta">{{ r.ownerName || '—' }} · {{ r.ownerPhone || '—' }} · {{ r.source === 'Self' ? 'Applied by the store' : 'Entered by an admin' }} · {{ (r.submittedAt ?? r.createdAt) | date: 'medium' }}</p>
              @if (r.reviewNote) { <p class="note">Note: {{ r.reviewNote }}</p> }
              @if (open() === r.id) {
                <dl>
                  <dt>Address</dt><dd>{{ r.address }}</dd><dt>Location</dt><dd>{{ r.latitude }}, {{ r.longitude }} · radius {{ r.serviceRadiusKm }} km</dd>
                  <dt>Owner email</dt><dd>{{ r.ownerEmail || '—' }}</dd><dt>Store phone</dt><dd>{{ r.storePhone || '—' }}</dd>
                  <dt>PAN</dt><dd>{{ r.pan || '—' }}</dd><dt>GST</dt><dd>{{ r.gstNumber || '—' }}</dd><dt>Licence</dt><dd>{{ r.licenseNumber || '—' }}</dd>
                  <dt>Bank</dt><dd>{{ r.bankAccountHolder }} · •••• {{ r.bankAccountLast4 }} · {{ r.bankIfsc }}</dd>
                </dl>
              }
              @if (deciding()?.id === r.id) {
                <div class="decide">
                  <label [for]="'note-' + r.id">{{ deciding()!.kind === 'reject' ? 'Why is it rejected?' : 'What information is needed?' }}</label>
                  <textarea [id]="'note-' + r.id" rows="2" maxlength="1000" [value]="note()" (input)="note.set($any($event.target).value)"></textarea>
                  <div class="btns"><button class="danger" [disabled]="!note().trim() || busy()" (click)="confirmDecision(r)">{{ deciding()!.kind === 'reject' ? 'Reject' : 'Send request' }}</button><button class="secondary" (click)="deciding.set(null)">Cancel</button></div>
                </div>
              }
              <div class="btns">
                <button class="link" (click)="open.set(open() === r.id ? null : r.id)">{{ open() === r.id ? 'Hide details' : 'Details' }}</button>
                @if (r.status === 'Draft' || r.status === 'NeedsInfo') { <button class="secondary" (click)="edit(r)">Edit</button> }
                @if (r.status === 'Submitted') {
                  <button class="primary" [disabled]="busy()" (click)="approve(r)">Approve</button>
                  <button class="secondary" (click)="decide(r, 'info')">Ask for information</button>
                  <button class="danger" (click)="decide(r, 'reject')">Reject</button>
                }
              </div>
            </article>
          }
        </div>
      }
    </section>
  `,
  styles: [`
    :host{display:block;font-family:'Inter',sans-serif;color:#fff}.page{max-width:1100px}
    h2{font:700 28px 'Space Grotesk',sans-serif;letter-spacing:-1px;margin:0 0 4px}.muted{color:#E9E4FF;font-size:12px;margin:0 0 16px}.error{color:#FFC6E2;font-weight:700}
    .top{display:flex;justify-content:space-between;gap:12px;align-items:flex-start;flex-wrap:wrap}
    .panel{background:rgba(20,17,24,.3);border-radius:24px;padding:22px}
    .filters{display:flex;gap:8px;flex-wrap:wrap;margin-bottom:16px}.filters button{border:0;border-radius:999px;padding:8px 14px;background:rgba(255,255,255,.12);color:#fff;font:700 11px 'Inter',sans-serif;cursor:pointer}.filters .on{background:#FFD400;color:#141118}
    .list{display:grid;gap:10px}article{background:#EAE4FF;color:#141118;border-radius:22px;padding:16px;display:grid;gap:8px}
    article[data-status=Approved]{background:#B9FFCF}article[data-status=Rejected]{background:#FFC6E2}article[data-status=NeedsInfo]{background:#FFF1A8}
    .row1{display:flex;justify-content:space-between;gap:10px;align-items:center}.ref{margin-left:10px;font:700 11px monospace;color:#5E5A66}
    .pill{padding:3px 10px;border-radius:999px;font-size:10px;font-weight:800;background:#C9C2F0}.meta{margin:0;font-size:11px;color:#5E5A66}.note{margin:0;font-size:12px;font-weight:700}
    dl{display:grid;grid-template-columns:120px 1fr;gap:4px 12px;font-size:12px;margin:4px 0}dt{color:#5E5A66}dd{margin:0;font-weight:700}
    .decide{display:grid;gap:6px}.decide textarea{border:2px solid #141118;border-radius:12px;padding:8px;font:500 12px 'Inter',sans-serif}
    .btns{display:flex;gap:8px;flex-wrap:wrap}
    button.primary,button.secondary,button.danger{border:0;border-radius:999px;padding:9px 16px;font:800 11px 'Inter',sans-serif;cursor:pointer}
    .primary{background:#FFD400;color:#141118}.secondary{background:#fff;color:#141118}.danger{background:#FB1A8E;color:#141118}button:disabled{opacity:.5;cursor:not-allowed}
    .link{background:none;border:0;color:#141118;font:800 11px 'Inter',sans-serif;text-decoration:underline;cursor:pointer}
  `],
})
export class StoreRegistrationsComponent implements OnInit {
  private readonly registrations = inject(StoreRegistrationService);
  private readonly toast = inject(ToastService);

  readonly labels = STATUS_LABELS;
  readonly filters: { label: string; value: StoreRegistrationStatus | undefined }[] = [
    { label: 'Needs review', value: 'Submitted' }, { label: 'Drafts', value: 'Draft' }, { label: 'Waiting for store', value: 'NeedsInfo' },
    { label: 'Approved', value: 'Approved' }, { label: 'Rejected', value: 'Rejected' }, { label: 'All', value: undefined },
  ];

  readonly mode = signal<Mode>('list');
  readonly filter = signal<StoreRegistrationStatus | undefined>('Submitted');
  readonly items = signal<StoreRegistration[]>([]);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly busy = signal(false);
  readonly errors = signal<string[]>([]);
  readonly open = signal<string | null>(null);
  readonly editing = signal<StoreRegistration | null>(null);
  readonly formInitial = signal<StoreRegistrationRequest>(emptyRegistration());
  readonly deciding = signal<{ id: string; kind: 'info' | 'reject' } | null>(null);
  readonly note = signal('');

  ngOnInit(): void { this.load(); }

  setFilter(value: StoreRegistrationStatus | undefined): void { this.filter.set(value); this.load(); }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.registrations.list(this.filter()).subscribe({
      next: items => { this.items.set(items); this.loading.set(false); },
      error: e => { this.error.set(e?.message ?? 'Unable to load applications'); this.loading.set(false); },
    });
  }

  startNew(): void { this.editing.set(null); this.formInitial.set(emptyRegistration()); this.errors.set([]); this.mode.set('form'); }

  edit(r: StoreRegistration): void {
    this.editing.set(r);
    this.formInitial.set({ ...r, bankAccountNumber: null });
    this.errors.set([]);
    this.mode.set('form');
  }

  backToList(): void { this.mode.set('list'); this.load(); }

  /** Saves the application as a draft or edit; with submit=true it also sends it for review. */
  save(request: StoreRegistrationRequest, submit: boolean): void {
    this.busy.set(true);
    this.errors.set([]);
    const current = this.editing();
    const saved$ = current ? this.registrations.update(current.id, request) : this.registrations.createDraft(request);
    saved$.subscribe({
      next: saved => {
        this.editing.set(saved);
        if (!submit) { this.busy.set(false); this.toast.show(`Draft saved. Reference ${saved.referenceCode}`, 'success'); return; }
        this.registrations.submit(saved.id).subscribe({
          next: done => { this.busy.set(false); this.toast.show(`Submitted for review. Reference ${done.referenceCode}`, 'success', 6000); this.backToList(); },
          error: e => this.fail(e),
        });
      },
      error: e => this.fail(e),
    });
  }

  approve(r: StoreRegistration): void {
    this.busy.set(true);
    this.registrations.approve(r.id).subscribe({
      next: () => { this.busy.set(false); this.toast.show(`${r.storeName} is approved and the store is created.`, 'success'); this.load(); },
      error: e => { this.busy.set(false); this.toast.show(e?.message ?? 'Could not approve', 'error', 6000); },
    });
  }

  decide(r: StoreRegistration, kind: 'info' | 'reject'): void { this.note.set(''); this.deciding.set({ id: r.id, kind }); }

  confirmDecision(r: StoreRegistration): void {
    const d = this.deciding();
    if (!d) return;
    this.busy.set(true);
    const call$ = d.kind === 'reject' ? this.registrations.reject(r.id, this.note().trim()) : this.registrations.requestInfo(r.id, this.note().trim());
    call$.subscribe({
      next: () => { this.busy.set(false); this.deciding.set(null); this.toast.show(d.kind === 'reject' ? 'Application rejected.' : 'Information requested.', 'success'); this.load(); },
      error: e => { this.busy.set(false); this.toast.show(e?.message ?? 'Could not save the decision', 'error', 6000); },
    });
  }

  private fail(e: { message?: string; details?: { errors?: string[] } }): void {
    this.busy.set(false);
    this.errors.set(e?.details?.errors?.length ? e.details.errors : [e?.message ?? 'Something went wrong. Please try again.']);
  }
}
