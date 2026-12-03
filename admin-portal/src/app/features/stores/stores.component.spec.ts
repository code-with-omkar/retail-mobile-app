import { AuthService } from '../../core/services/auth.service';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { provideRouter } from '@angular/router';
import { StoresComponent } from './stores.component';
import { ApiService } from '../../core/services/api.service';

const store = (over: Record<string, unknown> = {}) => ({ id: 's1', name: 'kharghar', address: 'Sector 7', isActive: true, ...over });

function open(get: (...a: any[]) => any) {
  TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: ApiService, useValue: { get } }, { provide: AuthService, useValue: { isAdmin: () => false } }] });
  const fixture = TestBed.createComponent(StoresComponent);
  fixture.detectChanges();
  fixture.detectChanges();
  return fixture;
}

const text = (f: { nativeElement: unknown }) => (f.nativeElement as HTMLElement).textContent ?? '';

beforeEach(() => localStorage.clear());

describe('StoresComponent', () => {
  it('lists each store with its address, first letter and Active / Inactive', () => {
    const f = open(() => of({ success: true, data: [store(), store({ id: 's2', name: 'Panvel', address: 'Station Rd', isActive: false })] }));

    expect(text(f)).toContain('kharghar');
    expect(text(f)).toContain('Sector 7');
    expect(text(f)).toContain('Active');
    expect(text(f)).toContain('Inactive');
    expect(Array.from((f.nativeElement as HTMLElement).querySelectorAll('.avatar')).map(a => a.textContent?.trim())).toEqual(['K', 'P']);
  });

  it('says so when there are no stores', () => {
    expect(text(open(() => of({ success: true, data: [] })))).toContain('No stores found.');
  });

  it('shows the message when loading fails', () => {
    const f = open(() => throwError(() => ({ message: 'Offline' })));
    expect(text(f)).toContain('Offline');
    expect(f.componentInstance.loading()).toBe(false);
  });

  it('shows each store its paid placement, and keeps the setup links for administrators', () => {
    const week = new Date(Date.now() + 3 * 86400000).toISOString();
    const f = open((url: string) => of({ success: true, data: url === '/placement/bids'
      ? [{ storeId: 's1', pincode: '410210', weekStart: week, status: 'Leading' }]
      : [store(), store({ id: 's2', name: 'Panvel' })] }));

    expect(text(f)).toContain('Sponsored in 410210');
    expect(text(f)).toContain('Not sponsored');
    expect(text(f)).toContain('Paid placement');
    expect(text(f)).not.toContain('Default commission');
  });
});
