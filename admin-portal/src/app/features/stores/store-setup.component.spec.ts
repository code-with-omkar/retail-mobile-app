import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { StoreSetupComponent } from './store-setup.component';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';

const times = { enabled: false, open: '09:00', close: '21:00', windowMinutes: 60, capacity: 10, cutoffMinutes: 60, daysAhead: 2, asapAllowed: true };

function open(post: (url: string, body?: any) => any) {
  const api = {
    get: vi.fn((url: string) => of({ success: true, data: url === '/admin/commission' ? { defaultPercent: 8, stores: [] } : url === '/admin/delivery-slots' ? { default: times, stores: [] } : [] })),
    post: vi.fn(post),
    put: vi.fn(() => of({ success: true })),
    delete: vi.fn(() => of({ success: true })),
  };
  TestBed.configureTestingModule({ providers: [{ provide: ApiService, useValue: api }, { provide: AuthService, useValue: { userContext: () => ({ organizationId: 'o1' }) } }] });
  const fixture = TestBed.createComponent(StoreSetupComponent);
  const c = fixture.componentInstance;
  const closed = vi.fn(), changed = vi.fn();
  c.closed.subscribe(closed); c.changed.subscribe(changed);
  c.open = true;
  c.start(null);
  fixture.detectChanges();
  return { api, c, fixture, closed, changed };
}

const filled = (c: StoreSetupComponent) => { c.form = { ...c.form, name: ' Vashi ', address: '1 Road', latitude: 19.07, longitude: 73, code: 'vsh' }; };
const made = (url: string) => of({ success: true, data: url === '/admin/stores' ? { id: 'n1' } : url === '/users' ? { id: 'u1' } : { temporaryPassword: 'Temp-123' } });

describe('StoreSetupComponent', () => {
  it('checks each step, then saves a plain store and closes', () => {
    const { api, c, closed, changed } = open(made);
    c.next();
    expect(c.step()).toBe(0);
    expect(c.error()).toContain('name');
    c.save();
    expect(api.post).not.toHaveBeenCalled();

    filled(c);
    c.save();
    expect(api.post).toHaveBeenCalledTimes(1);
    expect(api.post).toHaveBeenCalledWith('/admin/stores', expect.objectContaining({ name: 'Vashi', code: 'VSH', serviceRadiusKm: 6, phoneNumber: null }));
    expect(api.put).not.toHaveBeenCalled();
    expect(changed).toHaveBeenCalled();
    expect(closed).toHaveBeenCalled();
  });

  it('saves delivery times, commission and team with the store, and shows the temporary password', () => {
    const { api, c, fixture, closed } = open(made);
    filled(c);
    c.defaultTimes = false;
    c.ownPercent = true; c.percent = 5;
    Object.assign(c.members[0], { firstName: 'Asha', lastName: 'Rao', email: 'asha@example.com' });
    c.save();
    fixture.detectChanges();

    expect(api.put).toHaveBeenCalledWith('/admin/delivery-slots/stores/n1', expect.objectContaining({ open: '09:00' }));
    expect(api.put).toHaveBeenCalledWith('/admin/commission/stores/n1', { percent: 5 });
    expect(api.post).toHaveBeenCalledWith('/users', expect.objectContaining({ organizationId: 'o1', storeId: 'n1', storeIds: ['n1'], role: 'StoreStaff', staffCategory: 'StoreManager' }));
    expect(fixture.nativeElement.textContent).toContain('Temp-123');
    expect(closed).not.toHaveBeenCalled();
  });

  it('keeps the store when a person cannot be added, and says who', () => {
    const { c, fixture } = open(url => (url === '/users' ? throwError(() => ({ message: 'Email already used' })) : made(url)));
    filled(c);
    Object.assign(c.members[0], { firstName: 'Asha', lastName: 'Rao', email: 'asha@example.com' });
    c.save();
    fixture.detectChanges();

    expect(c.saved()?.id).toBe('n1');
    expect(c.finished()).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('Asha Rao (asha@example.com) was not fully added');
  });

  it('does not save while a person is half filled in', () => {
    const { api, c } = open(made);
    filled(c);
    c.members[0].firstName = 'Asha';
    c.save();
    expect(api.post).not.toHaveBeenCalled();
    expect(c.step()).toBe(3);
  });
});
