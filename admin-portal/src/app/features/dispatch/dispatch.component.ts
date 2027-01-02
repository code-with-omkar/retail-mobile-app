import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/services/api.service';
import { LoaderComponent } from '../../shared/components/loader/loader.component';

interface DispatchSettings { enabled: boolean; maxPartnerToStoreKm: number; maxStoreToCustomerKm: number; acceptSeconds: number; maxActiveDeliveries: number; }

/**
 * Automatic delivery offers. When on, a ready order is offered to the nearest free on-duty delivery partner, then the next one, until someone
 * accepts. When off (the default), stores give orders to partners by name, as before.
 */
@Component({
  selector: 'app-dispatch',
  standalone: true,
  imports: [CommonModule, FormsModule, LoaderComponent],
  template: `
    <section class="page">
      <header>
        <h2>Delivery dispatch</h2>
        <p class="muted">A ready order is offered to the nearest free delivery partner who is on duty in the delivery app, then the next one, until someone accepts. Distances are in a straight line. A store can still give an order to a partner by name at any time.</p>
      </header>
      <p *ngIf="error()" class="error" role="alert">{{ error() }}</p>
      <p *ngIf="notice()" class="notice" role="status">{{ notice() }}</p>
      <app-loader *ngIf="loading()" message="Loading…"></app-loader>

      <form class="card" *ngIf="!loading()" (ngSubmit)="save()" #f="ngForm">
        <label class="switch"><input type="checkbox" name="enabled" [(ngModel)]="enabled" /> <span><strong>Automatic offers are {{ enabled ? 'on' : 'off' }}</strong><small>When off, nothing is offered and stores assign orders by name.</small></span></label>
        <div class="grid">
          <label>Partner to store, up to (km)<input type="number" name="toStore" min="0.5" max="100" step="0.5" [(ngModel)]="maxPartnerToStoreKm" /><small>A partner farther from the store than this is not asked.</small></label>
          <label>Store to customer, up to (km)<input type="number" name="toCustomer" min="0.5" max="100" step="0.5" [(ngModel)]="maxStoreToCustomerKm" /><small>An order going farther is not offered; the store gives it to a partner by name.</small></label>
          <label>Time to accept (seconds)<input type="number" name="seconds" min="10" max="600" step="5" [(ngModel)]="acceptSeconds" /><small>Then the next nearest partner is asked.</small></label>
          <label>Orders at a time<input type="number" name="active" min="1" max="20" step="1" [(ngModel)]="maxActiveDeliveries" /><small>A partner already carrying this many is not asked.</small></label>
        </div>
        <div class="actions"><button type="submit" class="act dark" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save' }}</button></div>
      </form>
    </section>
  `,
  styles: [`
    .page{display:flex;flex-direction:column;gap:12px}
    .card{display:grid;gap:16px;background:var(--card,#fff);border:1px solid var(--border,#ececf0);border-radius:16px;padding:18px;max-width:720px}
    .grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(240px,1fr));gap:14px}
    label{display:grid;gap:6px;font-weight:600}
    label small,.switch small{display:block;font-weight:400;color:var(--muted,#62606e)}
    .switch{display:flex;align-items:flex-start;gap:10px}
    .actions{display:flex;justify-content:flex-end}
  `],
})
export class DispatchComponent implements OnInit {
  private readonly api = inject(ApiService);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly notice = signal<string | null>(null);

  enabled = false;
  maxPartnerToStoreKm: number | null = 5;
  maxStoreToCustomerKm: number | null = 8;
  acceptSeconds: number | null = 45;
  maxActiveDeliveries: number | null = 3;

  ngOnInit() {
    this.api.get<DispatchSettings>('/admin/dispatch-settings').subscribe({
      next: r => { this.fill(r.data); this.loading.set(false); },
      error: e => { this.error.set(e?.message ?? 'Could not load the dispatch settings.'); this.loading.set(false); },
    });
  }

  private fill(s: DispatchSettings | null | undefined) {
    if (!s) return;
    this.enabled = s.enabled; this.maxPartnerToStoreKm = s.maxPartnerToStoreKm; this.maxStoreToCustomerKm = s.maxStoreToCustomerKm;
    this.acceptSeconds = s.acceptSeconds; this.maxActiveDeliveries = s.maxActiveDeliveries;
  }

  save() {
    if (this.busy()) return;
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    const body: DispatchSettings = {
      enabled: this.enabled, maxPartnerToStoreKm: Number(this.maxPartnerToStoreKm ?? 0), maxStoreToCustomerKm: Number(this.maxStoreToCustomerKm ?? 0),
      acceptSeconds: Number(this.acceptSeconds ?? 0), maxActiveDeliveries: Number(this.maxActiveDeliveries ?? 0),
    };
    this.api.put<DispatchSettings>('/admin/dispatch-settings', body).subscribe({
      next: r => { this.busy.set(false); this.fill(r.data); this.notice.set('Saved. New offers use these.'); },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not save.'); },
    });
  }
}
