import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Observable, of, throwError } from 'rxjs';
import { StockComponent } from './stock.component';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { Role } from '../../core/models/domain.model';

const row = (over: Record<string, unknown> = {}) => ({
  productId: 'p1', productName: 'Milk', variantId: 'v1', variantLabel: '1 l', carried: true, available: 10, reorderThreshold: 2, priceOverride: null, basePrice: 40, mrp: null, ...over,
});

type Api = Partial<Record<'get' | 'put', (...a: any[]) => Observable<any>>>;

async function open(api: Api, role: Role = Role.StoreStaff) {
  TestBed.configureTestingModule({
    providers: [
      { provide: ApiService, useValue: api },
      { provide: AuthService, useValue: { hasRole: (r: Role) => r === role } },
    ],
  });
  const fixture: ComponentFixture<StockComponent> = TestBed.createComponent(StockComponent);
  fixture.detectChanges();
  await fixture.whenStable();
  fixture.detectChanges();
  return fixture;
}

const paged = (items: unknown[], over: Record<string, unknown> = {}) => ({ items, totalCount: items.length, matchingCount: items.length, carriedCount: items.length, ...over });
const ok = (data: unknown) => of({ success: true, data });
/** Answers the list with these rows, and the store list with none. */
const list = (items: unknown[]) => (url: string) => ok(url === '/stores' ? [] : paged(items));
/** The paging values of a first visit. */
const first = { search: null, carriedOnly: false, lowOnly: false, page: 1, pageSize: 20 };

const text = (f: ComponentFixture<unknown>) => (f.nativeElement as HTMLElement).textContent ?? '';

beforeEach(() => localStorage.clear());

describe('StockComponent', () => {
  it('store staff see their own store stock straight away, without choosing a store', async () => {
    const get = vi.fn((url: string) => ok(url === '/stores' ? [] : paged([row()])));
    const f = await open({ get });

    expect(get).toHaveBeenCalledWith('/stock/paged', { params: { storeId: null, ...first } }); // no store list came back: the server uses their own
    expect(text(f)).toContain('Milk');
    expect(f.componentInstance.isAdmin()).toBe(false);
  });

  it('an administrator starts on the first store by name', async () => {
    const get = vi.fn((url: string) => of({ success: true, data: url === '/stores' ? [{ id: 's3', name: 'Panvel', isActive: true }, { id: 's1', name: 'Belapur', isActive: true }, { id: 's2', name: 'Closed', isActive: false }] : paged([row()]) }));
    const f = await open({ get }, Role.Admin);

    expect(f.componentInstance.stores().map(s => s.name)).toEqual(['Belapur', 'Panvel']); // inactive stores are left out
    expect(f.componentInstance.storeId).toBe('s1');
    expect(get).toHaveBeenLastCalledWith('/stock/paged', { params: { storeId: 's1', ...first } });
    expect(f.componentInstance.rows()).toHaveLength(1);
  });

  it('search, "only what we sell" and the page numbers are asked of the server, from page 1 after a change', async () => {
    const get = vi.fn((url: string, _options?: any) => ok(url === '/stores' ? [] : paged([row()], { totalCount: 45, carriedCount: 7 })));
    const f = await open({ get });
    const c = f.componentInstance;
    const asked = () => get.mock.calls.at(-1)![1].params;

    expect(text(f)).toContain('of 45');
    c.goTo(3);
    expect(asked().page).toBe(3);

    vi.useFakeTimers();
    c.search(' bre');
    c.search(' brea ');
    const before = get.mock.calls.length;
    vi.advanceTimersByTime(300);
    vi.useRealTimers();
    expect(get.mock.calls.length).toBe(before + 1); // once, after typing pauses
    expect(asked()).toEqual({ storeId: null, search: 'brea', carriedOnly: false, lowOnly: false, page: 1, pageSize: 20 });

    c.goTo(2);
    c.onFilters({ sells: ['carried'] });
    expect(asked()).toEqual({ storeId: null, search: 'brea', carriedOnly: true, lowOnly: false, page: 1, pageSize: 20 });
    expect(c.panel().groups.at(-1)!.options[0].count).toBe(7);

    c.onFilters({ sells: ['low'] });
    expect(asked()).toEqual({ storeId: null, search: 'brea', carriedOnly: false, lowOnly: true, page: 1, pageSize: 20 });
    expect(c.panel().groups.at(-1)!.options.map(o => o.label)).toContain('Low in stock');

    c.clearFilters();
    expect(asked()).toEqual({ storeId: null, ...first });
  });

  it('keeps what was typed but not saved while moving between pages, and forgets it once saved', async () => {
    const pages: Record<number, unknown[]> = { 1: [row()], 2: [row({ variantId: 'v2', productName: 'Bread' })] };
    const get = vi.fn((url: string, options?: any) => ok(url === '/stores' ? [] : paged(pages[options.params.page], { totalCount: 40 })));
    const put = vi.fn((_url: string, body: any) => ok(row({ available: body.available })));
    const f = await open({ get, put });
    const c = f.componentInstance;

    c.rows()[0].available = 25;
    expect(c.unsaved()).toBe(1);
    c.goTo(2);
    expect(c.unsaved()).toBe(1);
    expect(c.isChanged(c.rows()[0])).toBe(false);
    c.goTo(1);
    expect(c.rows()[0].available).toBe(25);
    expect(c.isChanged(c.rows()[0])).toBe(true);

    c.save(c.rows()[0]);
    expect(c.unsaved()).toBe(0);
    expect(c.rows()[0].available).toBe(25);
  });

  it('goes back to the last page when the list got shorter', async () => {
    const get = vi.fn((url: string, options?: any) => ok(url === '/stores' ? [] : paged(options.params.page > 1 ? [] : [row()], { totalCount: 1 })));
    const f = await open({ get });

    f.componentInstance.goTo(4);

    expect(f.componentInstance.page()).toBe(1);
    expect(f.componentInstance.rows()).toHaveLength(1);
  });

  it('shows the server message when stock cannot be loaded', async () => {
    const f = await open({ get: () => throwError(() => ({ message: 'No store assigned' })) });
    expect(text(f)).toContain('No store assigned');
  });

  it('discountPercent compares the store price with the shared price, or the MRP when that is higher', async () => {
    const f = await open({ get: list([]) });
    const c = f.componentInstance;

    expect(c.discountPercent(row({ priceOverride: 30, basePrice: 40 }) as never)).toBe(25);
    expect(c.discountPercent(row({ priceOverride: 30, basePrice: 40, mrp: 60 }) as never)).toBe(50);
    expect(c.discountPercent(row({ priceOverride: null }) as never)).toBe(0);
  });

  it('save sends the numbers, and a store price only while the item is sold here', async () => {
    const put = vi.fn((_url: string, body: any) => of({ success: true, data: row({ available: body.available, priceOverride: body.priceOverride }) }));
    const f = await open({ get: list([row({ priceOverride: 35 })]), put });

    f.componentInstance.save(f.componentInstance.rows()[0]);
    expect(put).toHaveBeenLastCalledWith('/stock/v1', { carried: true, available: 10, reorderThreshold: 2, priceOverride: 35 });
    expect(f.componentInstance.notice()).toBe('Milk 1 l: saved.');

    const notSold = row({ carried: false, priceOverride: 35 }) as never;
    f.componentInstance.save(notSold);
    expect(put).toHaveBeenLastCalledWith('/stock/v1', { carried: false, available: 10, reorderThreshold: 2, priceOverride: null });
  });

  it('an administrator save names the store in the url', async () => {
    const put = vi.fn(() => of({ success: true, data: row() }));
    const get = vi.fn((url: string) => ok(url === '/stores' ? [] : paged([row()])));
    const f = await open({ get, put }, Role.ApplicationAdmin);

    f.componentInstance.storeId = 's1';
    f.componentInstance.save(row() as never);
    expect(put).toHaveBeenCalledWith('/stock/v1?storeId=s1', expect.anything());
  });

  it('a failed save shows the message and frees the Save buttons', async () => {
    const f = await open({ get: list([row()]), put: () => throwError(() => ({ message: 'Price too high' })) });

    f.componentInstance.save(f.componentInstance.rows()[0]);
    f.detectChanges();

    expect(text(f)).toContain('Price too high');
    expect(f.componentInstance.busyId()).toBeNull();
  });
});
