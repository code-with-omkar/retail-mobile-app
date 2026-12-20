import { TestBed } from '@angular/core/testing';
import { Observable, of, throwError } from 'rxjs';
import { DispatchComponent } from './dispatch.component';
import { ApiService } from '../../core/services/api.service';

type Call = (...a: any[]) => Observable<any>;
const defaults = { enabled: false, maxPartnerToStoreKm: 5, maxStoreToCustomerKm: 8, acceptSeconds: 45, maxActiveDeliveries: 3 };

function open(opts: { get?: Call; put?: Call } = {}) {
  const api = {
    get: vi.fn(opts.get ?? (() => of({ success: true, data: defaults }))),
    put: vi.fn(opts.put ?? ((_url: string, body: unknown) => of({ success: true, data: body }))),
  };
  TestBed.configureTestingModule({ providers: [{ provide: ApiService, useValue: api }] });
  const fixture = TestBed.createComponent(DispatchComponent);
  fixture.detectChanges();
  fixture.detectChanges();
  return { f: fixture, c: fixture.componentInstance, api };
}

describe('DispatchComponent', () => {
  it('starts off, with the limits the server sent', () => {
    const { f, c, api } = open();
    expect(api.get).toHaveBeenCalledWith('/admin/dispatch-settings');
    expect([c.enabled, c.maxPartnerToStoreKm, c.maxStoreToCustomerKm, c.acceptSeconds, c.maxActiveDeliveries]).toEqual([false, 5, 8, 45, 3]);
    expect(f.nativeElement.textContent).toContain('Automatic offers are off');
  });

  it('sends what the administrator typed and says it is saved', () => {
    const { f, c, api } = open();
    c.enabled = true; c.maxPartnerToStoreKm = 6; c.maxStoreToCustomerKm = 10; c.acceptSeconds = 30; c.maxActiveDeliveries = 2;
    c.save();
    f.detectChanges();
    expect(api.put).toHaveBeenCalledWith('/admin/dispatch-settings', { enabled: true, maxPartnerToStoreKm: 6, maxStoreToCustomerKm: 10, acceptSeconds: 30, maxActiveDeliveries: 2 });
    expect(f.nativeElement.textContent).toContain('Saved');
  });

  it('shows why the server refused', () => {
    const { f, c } = open({ put: () => throwError(() => ({ message: 'Time to accept must be between 10 and 600 seconds.' })) });
    c.save();
    f.detectChanges();
    expect(f.nativeElement.textContent).toContain('Time to accept must be between 10 and 600 seconds.');
  });

  it('shows a failure to load', () => {
    const { f } = open({ get: () => throwError(() => ({ message: 'offline' })) });
    expect(f.nativeElement.textContent).toContain('offline');
  });
});
