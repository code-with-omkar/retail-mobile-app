import { TestBed } from '@angular/core/testing';
import { Observable, of, throwError } from 'rxjs';
import { ReferralComponent } from './referral.component';
import { ApiService } from '../../core/services/api.service';

type Call = (...a: any[]) => Observable<any>;
const saved = { isEnabled: true, friendAmount: 50, referrerAmount: 75, minOrder: 199, validDays: 20 };

function open(opts: { get?: Call; put?: Call } = {}) {
  const api = {
    get: vi.fn(opts.get ?? (() => of({ success: true, data: { isEnabled: false, friendAmount: 0, referrerAmount: 0, minOrder: 0, validDays: 30 } }))),
    put: vi.fn(opts.put ?? ((_url: string, body: unknown) => of({ success: true, data: body }))),
  };
  TestBed.configureTestingModule({ providers: [{ provide: ApiService, useValue: api }] });
  const fixture = TestBed.createComponent(ReferralComponent);
  fixture.detectChanges();
  fixture.detectChanges();
  return { f: fixture, c: fixture.componentInstance, api };
}

describe('ReferralComponent', () => {
  it('starts with referrals off when nothing was set', () => {
    const { f, c, api } = open();
    expect(api.get).toHaveBeenCalledWith('/admin/referral-settings');
    expect(c.isEnabled).toBe(false);
    expect(f.nativeElement.textContent).toContain('Referrals are off');
  });

  it('sends what the administrator typed and says it is saved', () => {
    const { f, c, api } = open();
    c.isEnabled = true; c.friendAmount = 50; c.referrerAmount = 75; c.minOrder = 199; c.validDays = 20;
    c.save();
    f.detectChanges();
    expect(api.put).toHaveBeenCalledWith('/admin/referral-settings', saved);
    expect(f.nativeElement.textContent).toContain('Saved');
  });

  it('shows why the server refused', () => {
    const { f, c } = open({ put: () => throwError(() => ({ message: 'A coupon can last 1 to 365 days.' })) });
    c.save();
    f.detectChanges();
    expect(f.nativeElement.textContent).toContain('A coupon can last 1 to 365 days.');
  });

  it('shows a failure to load', () => {
    const { f } = open({ get: () => throwError(() => ({ message: 'offline' })) });
    expect(f.nativeElement.textContent).toContain('offline');
  });
});
