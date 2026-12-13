import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/services/api.service';
import { LoaderComponent } from '../../shared/components/loader/loader.component';

interface ReferralSettings { isEnabled: boolean; friendAmount: number; referrerAmount: number; minOrder: number; validDays: number; }

/**
 * Refer a friend: what each side gets. A friend who enters a customer's code before their first order gets a personal coupon; the customer
 * whose code it was gets one when that friend's first order is delivered. Changing the amounts affects coupons given from then on.
 */
@Component({
  selector: 'app-referral',
  standalone: true,
  imports: [CommonModule, FormsModule, LoaderComponent],
  template: `
    <section class="page">
      <header>
        <h2>Referral bonus</h2>
        <p class="muted">Customers share a code from Profile in the app. The friend gets a coupon when they enter it before their first order; the customer who shared it gets one when that friend's first order is delivered. Coupons already given keep what they were.</p>
      </header>
      <p *ngIf="error()" class="error" role="alert">{{ error() }}</p>
      <p *ngIf="notice()" class="notice" role="status">{{ notice() }}</p>
      <app-loader *ngIf="loading()" message="Loading…"></app-loader>

      <form class="card" *ngIf="!loading()" (ngSubmit)="save()" #f="ngForm">
        <label class="switch"><input type="checkbox" name="enabled" [(ngModel)]="isEnabled" /> <span><strong>Referrals are {{ isEnabled ? 'on' : 'off' }}</strong><small>When off, the app hides the codes and no coupons are given.</small></span></label>
        <div class="grid">
          <label>Friend gets (₹ off)<input type="number" name="friend" min="0" max="10000" step="1" [(ngModel)]="friendAmount" /></label>
          <label>Referrer gets (₹ off)<input type="number" name="referrer" min="0" max="10000" step="1" [(ngModel)]="referrerAmount" /></label>
          <label>Minimum order (₹)<input type="number" name="min" min="0" max="100000" step="1" [(ngModel)]="minOrder" /><small>Product total needed to use either coupon. 0 means no minimum.</small></label>
          <label>Coupon lasts (days)<input type="number" name="days" min="1" max="365" step="1" [(ngModel)]="validDays" /></label>
        </div>
        <div class="actions"><button type="submit" class="act dark" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save' }}</button></div>
      </form>
    </section>
  `,
  styles: [`
    .page{display:flex;flex-direction:column;gap:12px}
    .card{display:grid;gap:16px;background:var(--card,#fff);border:1px solid var(--border,#ececf0);border-radius:16px;padding:18px;max-width:640px}
    .grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(220px,1fr));gap:14px}
    label{display:grid;gap:6px;font-weight:600}
    label small,.switch small{display:block;font-weight:400;color:var(--muted,#62606e)}
    .switch{display:flex;align-items:flex-start;gap:10px}
    .actions{display:flex;justify-content:flex-end}
  `],
})
export class ReferralComponent implements OnInit {
  private readonly api = inject(ApiService);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly notice = signal<string | null>(null);

  isEnabled = false;
  friendAmount: number | null = 0;
  referrerAmount: number | null = 0;
  minOrder: number | null = 0;
  validDays: number | null = 30;

  ngOnInit() {
    this.api.get<ReferralSettings>('/admin/referral-settings').subscribe({
      next: r => { this.fill(r.data); this.loading.set(false); },
      error: e => { this.error.set(e?.message ?? 'Could not load the referral settings.'); this.loading.set(false); },
    });
  }

  private fill(s: ReferralSettings | null | undefined) {
    if (!s) return;
    this.isEnabled = s.isEnabled; this.friendAmount = s.friendAmount; this.referrerAmount = s.referrerAmount; this.minOrder = s.minOrder; this.validDays = s.validDays;
  }

  save() {
    if (this.busy()) return;
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    const body: ReferralSettings = {
      isEnabled: this.isEnabled, friendAmount: Number(this.friendAmount ?? 0), referrerAmount: Number(this.referrerAmount ?? 0),
      minOrder: Number(this.minOrder ?? 0), validDays: Number(this.validDays ?? 30),
    };
    this.api.put<ReferralSettings>('/admin/referral-settings', body).subscribe({
      next: r => { this.busy.set(false); this.fill(r.data); this.notice.set('Saved. Coupons given from now on use these.'); },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not save.'); },
    });
  }
}
