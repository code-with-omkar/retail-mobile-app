import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { Role, StaffCategory } from '../../core/models/domain.model';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { ConfigService } from '../../core/services/config.service';
import { planImport } from './catalogue-import';
import { CatalogueComponent } from './catalogue.component';

const categories = [
  { id: 'c1', name: 'Dairy', parentCategoryId: null, isActive: true, storeId: null },
  { id: 'c2', name: 'Paneer', parentCategoryId: 'c1', isActive: true, storeId: 's1' },
];
const line = (over: Record<string, unknown> = {}) => ({ productId: 'p1', productName: 'Milk', variantId: 'v1', variantLabel: '1 l', carried: true, available: 10, reorderThreshold: 2, priceOverride: null, basePrice: 40, productStoreId: null, ...over });

function open(role: Role, staffCategory?: StaffCategory) {
  const api = {
    get: vi.fn((url: string) => of({ success: true, data: url === '/stores' ? [{ id: 's1', name: 'Vashi', isActive: true }] : url.endsWith('/categories') ? categories : url === '/stock/paged' ? { items: [line(), line({ variantId: 'v1b', variantLabel: '500 ml', available: 4 }), line({ productId: 'p2', variantId: 'v2', productName: 'Own paneer', productStoreId: 's1' })], totalCount: 2 } : { items: [], totalCount: 0 } })),
    put: vi.fn(() => of({ success: true })),
    post: vi.fn(),
  };
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      { provide: ApiService, useValue: api },
      { provide: AuthService, useValue: { hasRole: (r: Role) => r === role, userContext: () => ({ storeId: 's1', staffCategory }) } },
      { provide: ConfigService, useValue: { getBaseUrl: () => 'http://x/api' } },
    ],
  });
  const fixture = TestBed.createComponent(CatalogueComponent);
  fixture.detectChanges();
  fixture.detectChanges();
  return { api, fixture, c: fixture.componentInstance, root: fixture.nativeElement as HTMLElement };
}

const button = (root: HTMLElement, text: string) => Array.from(root.querySelectorAll('button')).filter(b => b.textContent?.trim() === text);

describe('CatalogueComponent', () => {
  it('a store manager starts on their store, changes only their own things, and saves price and stock in the row', () => {
    const { api, c, root, fixture } = open(Role.StoreStaff, StaffCategory.StoreManager);

    expect(c.storeId()).toBe('s1');
    // It opens on all products with every category in play; the category cards are one press away.
    expect(c.inList()).toBe(true);
    expect(c.categoryId()).toBe('');
    expect(button(root, 'All categories').length).toBe(1);
    expect(root.querySelectorAll('.pen').length).toBe(0);
    c.home();
    fixture.detectChanges();
    expect(root.querySelectorAll('.tile').length).toBe(2);
    c.openCategory('c1');
    fixture.detectChanges();
    expect(root.textContent).toContain('Paneer');
    expect(button(root, 'Manage categories').length).toBe(1);
    expect(button(root, '＋ Product').length).toBe(1);
    // Edit only on the store's own product, and the pencil only on the store's own category.
    expect(button(root, 'Edit').length).toBe(1);
    expect(root.querySelectorAll('.pen').length).toBe(1);

    // One line for a product, with its sizes to choose from.
    expect(root.querySelectorAll('.table .row:not(.head)').length).toBe(2);
    expect(root.querySelectorAll('select.size option').length).toBe(2);

    const row = c.rows()[0];
    const small = c.size(row);
    small.price = 38; small.stock = 7;
    c.save(row);
    expect(api.put).toHaveBeenCalledTimes(1);
    expect(api.put).toHaveBeenCalledWith('/stock/v1?storeId=s1', { carried: true, available: 7, reorderThreshold: 2, priceOverride: 38 });

    // A size changed before switching to another is saved with it.
    small.edited = true; row.pick = 'v1b';
    c.save(row);
    expect(api.put).toHaveBeenCalledTimes(3);
    expect(api.put).toHaveBeenLastCalledWith('/stock/v1b?storeId=s1', { carried: true, available: 4, reorderThreshold: 2, priceOverride: null });
  });

  it('a store employee keeps stock but cannot add or change products', () => {
    const { api, c, root, fixture } = open(Role.StoreStaff, StaffCategory.StoreEmployee);
    c.openAll();
    fixture.detectChanges();

    expect(api.get).toHaveBeenCalledWith('/catalog/categories');
    expect(button(root, '＋ Product').length).toBe(0);
    expect(button(root, 'Edit').length).toBe(0);
    expect(button(root, 'Save').length).toBe(2);
  });

  it('an administrator starts on the shared prices', () => {
    const { api, c, fixture, root } = open(Role.Admin);

    expect(c.storeId()).toBe('');
    c.openCategory('c1');
    expect(api.get).toHaveBeenLastCalledWith('/admin/catalog/products', { params: expect.objectContaining({ categoryId: ['c1', 'c2'] }) });
    c.home();
    fixture.detectChanges();
    expect(root.querySelectorAll('.tile').length).toBe(2);
  });
});

describe('planImport', () => {
  const products = [{ id: 'p1', name: 'Milk', description: '', categoryId: 'c1', categoryName: 'Dairy', unitOfMeasure: '1 l', imageUrl: null, isActive: true, storeId: null, variants: [{ id: 'v1', sku: 'M', label: '1 l', price: 40, mrp: null, sortOrder: 0, isDefault: true, isActive: true }] }];
  const file = 'category,sub_category,product,size,price,mrp,stock\n' +
    'Dairy,,Milk,1 l,,,25\n' +
    'Dairy,,Milk,500 ml,22,,5\n' +
    'Bakery,Breads,Brown bread,400 g,45,,10\n' +
    'Bakery,,Cake,1 pc,,,\n';

  it('says what each line will do, which categories are new, and what is wrong', () => {
    const plan = planImport(file, { categories, products, storeId: 's1', isAdmin: false });

    expect(plan.lines.map(l => l.action)).toEqual(['stock only', 'new size', 'new product', 'new product']);
    expect(plan.lines[0].problems).toEqual([]);
    expect(plan.lines[1].problems[0]).toContain('only an administrator');
    expect(plan.lines[3].problems).toContain('Price is missing');
    expect(plan.newCategories).toEqual([{ name: 'Bakery', parent: '' }, { name: 'Breads', parent: 'Bakery' }]);
  });

  it('needs a store for stock, and the column names', () => {
    expect(planImport(file, { categories, products, storeId: '', isAdmin: true }).lines[2].problems).toContain('Choose a store to set stock');
    expect(() => planImport('product,price\nx,1', { categories, products, storeId: '', isAdmin: true })).toThrowError(/Missing: category, size/);
  });
});
