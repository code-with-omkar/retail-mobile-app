import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Observable, concat, tap, toArray } from 'rxjs';
import { Role, StaffCategory, Store } from '../../core/models/domain.model';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { ConfigService } from '../../core/services/config.service';
import { LoaderComponent } from '../../shared/components/loader/loader.component';
import { DEFAULT_PAGE_SIZE, PaginationComponent } from '../../shared/components/pagination/pagination.component';
import { storeChoices } from '../../shared/utils/stores';
import { CategoryEditorComponent, ProductEditorComponent } from './catalogue-editors.component';
import { CatalogueUploadComponent } from './catalogue-upload.component';
import { CatalogueCategory, CatalogueProductPage, CatalogueRow, CatalogueSize, StockLines, branches, mediaUrl } from './catalogue.types';

const money = (value: unknown) => (value === null || value === '' || value === undefined ? null : Number(value));

/**
 * Opens on the categories. Opening one shows what is inside it: its sub-categories and products, where products are added and each row's
 * price and stock are kept. With a store chosen a row is that store's price and stock; without one (administrators) the shared price.
 * Administrators and store managers add and change; store employees keep stock.
 */
@Component({
  selector: 'app-catalogue',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, LoaderComponent, PaginationComponent, CategoryEditorComponent, ProductEditorComponent, CatalogueUploadComponent],
  template: `
    <section class="page">
      <header>
        <div class="titles">
          <h2>Catalogue</h2>
          <p class="muted" *ngIf="!inList()">Open a category to see its products, or <button type="button" class="link" (click)="openAll()">see all products</button>.<ng-container *ngIf="canEdit()"> To add a product: open its category, then press <b>＋ Product</b>.</ng-container></p>
          <p class="muted" *ngIf="inList()">{{ storeId() ? 'Choose the size, change its price or stock, then press Save.' : 'These prices are for all stores. Choose a store to set stock.' }}</p>
        </div>
        <div class="head-actions" *ngIf="canEdit()">
          <button type="button" class="act" (click)="upload.set(true)">Upload file</button>
          <button type="button" class="act" *ngIf="!inList() || !top()" (click)="editCategory(null)">＋ Category</button>
          <button type="button" class="act" *ngIf="inList() && top()" (click)="editCategory(null, top()!.id)">＋ Sub-category</button>
          <button type="button" class="primary" (click)="editProduct(null)">＋ Product</button>
        </div>
      </header>

      <div class="toolbar">
        <label class="field" *ngIf="stores().length || isAdmin()">Store
          <select name="store" [ngModel]="storeId()" (ngModelChange)="chooseStore($event)">
            <option value="" *ngIf="isAdmin()">All stores (shared prices)</option>
            <option *ngFor="let s of stores()" [value]="s.id">{{ s.name }}</option>
          </select></label>
        <input type="search" name="q" aria-label="Search product" placeholder="Search any product" [value]="query" (input)="search($any($event.target).value)" />
        <label class="check" *ngIf="inList() && storeId()"><input type="checkbox" name="carried" [ngModel]="carriedOnly" (ngModelChange)="onlyCarried($event)" /> Only what we sell</label>
        <a class="link" *ngIf="isAdmin()" routerLink="/products">Marathi text and more</a>
      </div>
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
      <p class="notice" role="status" *ngIf="notice()">{{ notice() }}</p>

      <nav class="crumbs" aria-label="Where you are" *ngIf="inList()">
        <button type="button" class="back" (click)="home()">Manage categories</button>
        <ng-container *ngIf="parent() as p"><button type="button" class="crumb" (click)="openCategory(p.id)">{{ p.name }}</button><span>›</span></ng-container>
        <strong>{{ title() }}</strong>
      </nav>

      <div class="cards" *ngIf="!inList()">
        <div class="tile all"><button type="button" class="open" (click)="openAll()"><span class="pic">★</span><strong>All products</strong><small>Everything in one list</small></button></div>
        <div class="tile" *ngFor="let b of tree()" [class.off]="!b.category.isActive">
          <button type="button" class="open" (click)="openCategory(b.category.id)">
            <img class="pic" *ngIf="b.category.imageUrl" [src]="img(b.category.imageUrl)" alt="" /><span class="pic" *ngIf="!b.category.imageUrl">{{ b.category.name.charAt(0).toUpperCase() }}</span>
            <strong>{{ b.category.name }}</strong>
            <small>{{ summary(b) }}</small>
            <em *ngIf="b.category.storeId">store</em><em *ngIf="!b.category.isActive">hidden</em>
          </button>
          <button type="button" class="pen" *ngIf="mayChange(b.category.storeId)" [attr.aria-label]="'Edit category ' + b.category.name" title="Edit category" (click)="editCategory(b.category)">✎</button>
        </div>
      </div>

      <ng-container *ngIf="inList()">
        <div class="chips" aria-label="Categories">
          <button type="button" [class.on]="!categoryId()" (click)="openAll()">All categories</button>
          <button type="button" *ngFor="let b of tree()" [class.on]="top()?.id === b.category.id" (click)="openCategory(b.category.id)">{{ b.category.name }}</button>
        </div>
        <div class="chips" *ngIf="top() as t">
          <button type="button" [class.on]="categoryId() === t.id" (click)="openCategory(t.id)">Everything in {{ t.name }}</button>
          <span class="chip" *ngFor="let c of subs()">
            <button type="button" [class.on]="categoryId() === c.id" (click)="openCategory(c.id)">{{ c.name }}</button>
            <button type="button" class="pen" *ngIf="mayChange(c.storeId)" [attr.aria-label]="'Edit category ' + c.name" title="Edit category" (click)="editCategory(c)">✎</button>
          </span>
        </div>
        <app-loader *ngIf="loading()" message="Loading products…"></app-loader>
        <p class="muted" *ngIf="!loading() && !rows().length">No products here yet.<ng-container *ngIf="canEdit()"> Press ＋ Product to add the first one.</ng-container></p>
        <div class="table" *ngIf="rows().length">
          <div class="row head" [class.shared]="!storeId()"><span></span><span>Product</span><span>Size</span><span>Price (₹)</span><span *ngIf="storeId()">Stock</span><span *ngIf="storeId()">Sells</span><span></span></div>
          <ng-container *ngFor="let r of rows(); trackBy: byProduct">
            <div class="row" [class.shared]="!storeId()" *ngIf="size(r) as s">
              <span><img class="thumb" *ngIf="r.imageUrl" [src]="img(r.imageUrl)" alt="" /><span class="thumb ph" *ngIf="!r.imageUrl">{{ r.name.charAt(0).toUpperCase() }}</span></span>
              <strong>{{ r.name }}<em *ngIf="r.own">store</em></strong>
              <select class="size" *ngIf="r.sizes.length > 1" [name]="'z' + r.productId" [(ngModel)]="r.pick" [attr.aria-label]="'Size of ' + r.name">
                <option *ngFor="let o of r.sizes" [value]="o.variantId">{{ o.size }}</option>
              </select>
              <span *ngIf="r.sizes.length === 1">{{ s.size }}</span>
              <input type="number" min="0.01" step="0.01" [name]="'p' + r.productId" [ngModel]="s.price" (ngModelChange)="s.price = $event; s.edited = true" [disabled]="storeId() ? !s.carried : !isAdmin()" [placeholder]="'' + s.sharedPrice" [attr.aria-label]="'Price of ' + r.name + ' ' + s.size" />
              <input *ngIf="storeId()" type="number" min="0" step="1" [name]="'s' + r.productId" [ngModel]="s.stock" (ngModelChange)="s.stock = $event; s.edited = true" [disabled]="!s.carried" [attr.aria-label]="'Stock of ' + r.name + ' ' + s.size" />
              <input *ngIf="storeId()" type="checkbox" [name]="'c' + r.productId" [ngModel]="s.carried" (ngModelChange)="s.carried = $event; s.edited = true" [attr.aria-label]="'Sells ' + r.name + ' ' + s.size" />
              <span class="buttons">
                <button type="button" class="act" [disabled]="busyId() === r.productId" (click)="save(r)">Save</button>
                <button type="button" class="act" *ngIf="mayChange(r.own ? storeId() || 'own' : null)" (click)="editProduct(r.productId)">Edit</button>
              </span>
            </div>
          </ng-container>
        </div>
        <app-pagination [page]="page()" [pageSize]="pageSize()" [total]="total()" (pageChange)="goTo($event)" (pageSizeChange)="resize($event)"></app-pagination>
      </ng-container>

      <app-category-editor [open]="categoryOpen()" [category]="editingCategory()" [categories]="categories()" [startParentId]="newParent()" [storeId]="isAdmin() ? '' : storeId()" (closed)="categoryOpen.set(false)" (changed)="changed($event)"></app-category-editor>
      <app-product-editor [open]="productOpen()" [productId]="editingProduct()" [categories]="categories()" [startCategoryId]="categoryId()" [storeId]="storeId()" (closed)="productOpen.set(false)" (changed)="changed($event)"></app-product-editor>
      <app-catalogue-upload [open]="upload()" [categories]="categories()" [storeId]="storeId()" [isAdmin]="isAdmin()" (closed)="upload.set(false)" (changed)="changed($event)"></app-catalogue-upload>
    </section>
  `,
  styles: [`
    :host{display:flex;flex-direction:column;color:var(--ink)}
    .page{width:100%;flex:1;min-height:0;display:flex;flex-direction:column;gap:12px}
    header{display:flex;justify-content:space-between;align-items:flex-end;gap:12px 16px;flex-wrap:wrap}
    .titles{flex:1 1 260px;min-width:0}
    .toolbar{display:flex;gap:10px 14px;flex-wrap:wrap;align-items:center;background:var(--card-bg,#F5F5F7);color:#141118;border-radius:18px;padding:10px 14px}
    .toolbar select,.toolbar input[type=search]{height:38px;box-sizing:border-box}
    .toolbar input[type=search]{flex:1 1 200px}
    .toolbar .link{color:#141118}
    h2{font-family:var(--display);font-size:28px;letter-spacing:-1px;margin:0 0 4px}
    .muted{color:var(--muted);font-size:13px;margin:0}
    .head-actions,.crumbs,.chips{display:flex;gap:10px;flex-wrap:wrap;align-items:center}
    .crumbs strong{font-size:16px}
    .back{border:1px solid #D9D7DF;background:#fff;color:#141118;border-radius:999px;padding:9px 16px;font:800 12px 'Plus Jakarta Sans',sans-serif;cursor:pointer}
    .crumb{border:0;background:transparent;color:var(--ink);font:700 14px 'Plus Jakarta Sans',sans-serif;text-decoration:underline;cursor:pointer;padding:0}
    .cards{flex:1;min-height:0;overflow-y:auto;display:grid;grid-template-columns:repeat(auto-fill,minmax(180px,1fr));grid-auto-rows:max-content;gap:14px;align-content:start;padding:2px}
    .tile{position:relative;background:#fff;color:#141118;border-radius:20px}
    .tile.off{opacity:.6}
    .open{width:100%;height:100%;display:grid;gap:6px;justify-items:center;align-content:start;text-align:center;border:0;background:transparent;border-radius:20px;padding:18px 12px;color:#141118;font:inherit;cursor:pointer}
    .open:hover{box-shadow:0 12px 30px rgba(40,24,90,.18)}
    .open strong{font-size:14px}
    .open small{font-size:11px;color:#5E5A66}
    .pic{width:76px;height:76px;border-radius:22px;object-fit:cover;display:grid;place-items:center;background:#EEEAFF;font:800 28px var(--display)}
    .tile.all .pic{background:var(--yellow)}
    .tile>.pen{position:absolute;top:8px;right:8px}
    .chip{display:inline-flex;gap:4px;align-items:center}
    .chips button:not(.pen){border:1px solid #D9D7DF;background:#fff;color:#141118;border-radius:999px;padding:8px 14px;font:700 12px 'Plus Jakarta Sans',sans-serif;cursor:pointer}
    .chips button.on:not(.pen){background:var(--yellow);border-color:var(--yellow)}
    .link{color:var(--ink);font-size:12px;font-weight:700}
    label{display:flex;gap:8px;align-items:center;font-size:12px;font-weight:700}
    input,select{border:1.5px solid #D9D7DF;border-radius:12px;padding:8px 10px;font:inherit;font-size:12px;background:#fff;color:#141118;min-width:0}
    input[type=checkbox]{width:18px;height:18px;margin:0;justify-self:start}
    em{font-style:normal;font-size:9px;font-weight:800;border-radius:999px;padding:1px 7px;margin-left:6px;background:#EEEAFF;color:#141118}
    .pen{border:0;background:#EEEAFF;color:#141118;border-radius:50%;width:26px;height:26px;cursor:pointer}
    .table{flex:1;min-height:200px;background:var(--card-bg,#F5F5F7);border-radius:20px;overflow:auto}
    .row{display:grid;grid-template-columns:40px minmax(104px,2fr) minmax(86px,1fr) minmax(72px,.9fr) minmax(60px,.7fr) 40px 78px;gap:8px;align-items:center;padding:8px 12px;border-top:1px solid rgba(20,17,24,.12);min-width:570px;font-size:12px;color:var(--on-card-muted,#5E5A66)}
    .row.shared{grid-template-columns:40px minmax(104px,2fr) minmax(86px,1fr) minmax(72px,1fr) 78px}
    .row input[type=number],.row select{width:100%;height:36px;box-sizing:border-box}
    .row strong{color:var(--on-card,#141118)}
    .head{border-top:0;font-size:10px;font-weight:700;text-transform:uppercase}
    .thumb{width:40px;height:40px;border-radius:10px;object-fit:cover;display:grid;place-items:center;background:#EEEAFF;color:#141118;font-weight:800}
    .buttons{display:flex;gap:6px;justify-content:flex-end}
    .primary,.act{border-radius:999px;font:800 11px 'Plus Jakarta Sans',sans-serif;cursor:pointer;color:#141118;padding:8px 14px}
    .primary{border:1px solid var(--yellow);background:var(--yellow)}
    .act{border:1px solid #D5CEF5;background:#EEEAFF}
    button:disabled{opacity:.5;cursor:default}
    .error{color:var(--danger);font-weight:700;font-size:12px;margin:0}
    .notice{color:var(--success);font-weight:700;font-size:12px;margin:0}
  `],
})
export class CatalogueComponent implements OnInit, OnDestroy {
  private api = inject(ApiService);
  private auth = inject(AuthService);
  private config = inject(ConfigService);

  readonly stores = signal<Store[]>([]);
  readonly storeId = signal('');
  readonly categories = signal<CatalogueCategory[]>([]);
  readonly categoryId = signal('');
  readonly tree = computed(() => branches(this.categories()));
  /** True: a list of products, which opens on all categories at once; false: the category cards, for managing categories. */
  readonly inList = signal(true);
  private readonly chosen = computed(() => this.categories().find(c => c.id === this.categoryId()) ?? null);
  /** The main category being looked in, also when one of its sub-categories is chosen. */
  readonly top = computed(() => { const c = this.chosen(); return c?.parentCategoryId ? this.categories().find(x => x.id === c.parentCategoryId) ?? c : c; });
  readonly parent = computed(() => (this.chosen()?.parentCategoryId ? this.top() : null));
  readonly subs = computed(() => this.tree().find(b => b.category.id === this.top()?.id)?.subs ?? []);
  readonly title = computed(() => this.chosen()?.name ?? 'All products');
  readonly newParent = signal('');
  readonly rows = signal<CatalogueRow[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = signal<number>(DEFAULT_PAGE_SIZE);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly notice = signal<string | null>(null);
  readonly busyId = signal<string | null>(null);

  readonly categoryOpen = signal(false);
  readonly editingCategory = signal<CatalogueCategory | null>(null);
  readonly productOpen = signal(false);
  readonly editingProduct = signal<string | null>(null);
  readonly upload = signal(false);

  query = '';
  carriedOnly = false;
  private asked = 0;
  private timer?: ReturnType<typeof setTimeout>;

  isAdmin(): boolean { return this.auth.hasRole(Role.ApplicationAdmin) || this.auth.hasRole(Role.Admin); }
  /** Administrators and store managers add and change; store employees only keep stock. */
  canEdit(): boolean { return this.isAdmin() || this.auth.userContext()?.staffCategory === StaffCategory.StoreManager; }
  /** Shared things (no store) are changed by administrators only. */
  mayChange(owner: string | null | undefined): boolean { return this.isAdmin() || (this.canEdit() && !!owner); }

  byProduct = (_: number, r: CatalogueRow) => r.productId;
  size(r: CatalogueRow): CatalogueSize { return r.sizes.find(s => s.variantId === r.pick) ?? r.sizes[0]; }
  img(url: string) { return mediaUrl(this.config.getBaseUrl(), url); }

  ngOnInit() {
    this.loadCategories();
    this.api.get<Store[]>('/stores').subscribe({
      next: r => {
        this.stores.set(storeChoices(r.data));
        // Staff start on their own store; an administrator on the shared prices.
        if (!this.isAdmin()) {
          const own = this.auth.userContext()?.storeId;
          this.storeId.set(this.stores().find(s => s.id === own)?.id ?? this.stores()[0]?.id ?? '');
        }
        this.load();
      },
      error: () => this.load(),
    });
  }

  ngOnDestroy() { clearTimeout(this.timer); }

  loadCategories() {
    // Employees may not read the editing list; they get the shared categories.
    this.api.get<CatalogueCategory[]>(this.canEdit() ? '/admin/catalog/categories' : '/catalog/categories').subscribe({
      next: r => this.categories.set((r.data ?? []).map(c => ({ ...c, isActive: c.isActive ?? true }))),
      error: e => this.error.set(e?.message ?? 'Could not load the categories.'),
    });
  }

  chooseStore(id: string) { this.storeId.set(id); this.goTo(1); }
  openCategory(id: string) { this.categoryId.set(id); this.inList.set(true); this.goTo(1); }
  openAll() { this.openCategory(''); }
  /** Back to the category cards. */
  home() { this.query = ''; this.categoryId.set(''); this.inList.set(false); this.notice.set(null); this.error.set(null); }

  /** "2 sub-categories · 7 products". The count is left out when it is not known. */
  summary(b: { category: CatalogueCategory; subs: CatalogueCategory[] }): string {
    const parts: string[] = [];
    if (b.subs.length) parts.push(b.subs.length + (b.subs.length === 1 ? ' sub-category' : ' sub-categories'));
    if (b.category.productCount !== undefined) {
      const n = [b.category, ...b.subs].reduce((sum, c) => sum + (c.productCount ?? 0), 0);
      parts.push(n + (n === 1 ? ' product' : ' products'));
    }
    return parts.join(' · ');
  }
  onlyCarried(on: boolean) { this.carriedOnly = on; this.goTo(1); }
  resize(size: number) { this.pageSize.set(size); this.goTo(1); }
  goTo(page: number) { this.page.set(page); this.notice.set(null); this.load(); }

  search(value: string) {
    this.query = value;
    clearTimeout(this.timer);
    // Typing on the category cards searches every product.
    if (value.trim()) this.inList.set(true);
    this.timer = setTimeout(() => this.goTo(1), 300);
  }

  load() {
    clearTimeout(this.timer);
    const request = ++this.asked, store = this.storeId(), category = this.categoryId(), search = this.query.trim() || null;
    // Staff always have a store; without one there is nothing to list.
    if (!store && !this.isAdmin()) { this.rows.set([]); this.total.set(0); return; }
    this.loading.set(true); this.error.set(null);
    const done = (rows: CatalogueRow[], total: number) => {
      if (request !== this.asked) return; // an older answer arriving late
      this.rows.set(rows); this.total.set(total); this.loading.set(false);
    };
    const failed = (e: any) => {
      if (request !== this.asked) return;
      this.rows.set([]); this.total.set(0); this.loading.set(false);
      this.error.set(e?.message ?? 'Could not load the products.');
    };

    if (store) {
      this.api.get<StockLines>('/stock/paged', { params: { storeId: store, categoryId: category || null, search, carriedOnly: this.carriedOnly, byProduct: true, page: this.page(), pageSize: this.pageSize() } }).subscribe({
        next: r => {
          const rows = new Map<string, CatalogueRow>();
          for (const x of r.data?.items ?? []) {
            const row = rows.get(x.productId) ?? { productId: x.productId, name: x.productName, imageUrl: x.imageUrl ?? null, own: !!x.productStoreId, sizes: [], pick: x.variantId };
            row.sizes.push({ variantId: x.variantId, size: x.variantLabel, price: x.priceOverride ?? null, sharedPrice: x.basePrice ?? 0, carried: x.carried, stock: x.available, reorderThreshold: x.reorderThreshold });
            rows.set(x.productId, row);
          }
          // Show first a size the store sells.
          for (const row of rows.values()) row.pick = (row.sizes.find(s => s.carried) ?? row.sizes[0]).variantId;
          done([...rows.values()], r.data?.totalCount ?? 0);
        },
        error: failed,
      });
      return;
    }

    // A main category also lists what is in its sub-categories.
    const ids = category ? [category, ...this.categories().filter(c => c.parentCategoryId === category).map(c => c.id)] : null;
    this.api.get<CatalogueProductPage>('/admin/catalog/products', { params: { categoryId: ids, search, page: this.page(), pageSize: this.pageSize() } }).subscribe({
      next: r => done((r.data?.items ?? []).filter(p => p.variants.length).map(p => ({
        productId: p.id, name: p.name, imageUrl: p.imageUrl, own: !!p.storeId, pick: p.variants[0].id,
        sizes: p.variants.map(v => ({ variantId: v.id, size: v.label, price: v.price, sharedPrice: v.price, carried: true, stock: 0, reorderThreshold: 5, variant: v })),
      })), r.data?.totalCount ?? 0),
      error: failed,
    });
  }

  /** Saves the size on screen, and any other size of the product that was changed before switching. */
  save(r: CatalogueRow) {
    if (this.busyId()) return;
    const store = this.storeId();
    const sizes = r.sizes.filter(s => s.edited || s.variantId === r.pick);
    if (!store && sizes.some(s => !money(s.price) || !s.variant)) { this.error.set('Give a price above 0.'); return; }
    const calls = sizes.map(s => {
      const price = money(s.price), v = s.variant!;
      const call: Observable<unknown> = store
        ? this.api.put('/stock/' + s.variantId + '?storeId=' + store, { carried: s.carried, available: Number(s.stock) || 0, reorderThreshold: s.reorderThreshold, priceOverride: s.carried && price ? price : null })
        : this.api.put(`/admin/catalog/products/${r.productId}/variants/${v.id}`, { sku: v.sku, label: v.label, price, mrp: v.mrp !== null && v.mrp >= price! ? v.mrp : null, sortOrder: v.sortOrder, isActive: v.isActive });
      return call.pipe(tap(() => { s.edited = false; if (!store) s.sharedPrice = price!; }));
    });
    this.busyId.set(r.productId); this.error.set(null); this.notice.set(null);
    concat(...calls).pipe(toArray()).subscribe({
      next: () => { this.busyId.set(null); this.notice.set(r.name + ' ' + sizes.map(s => s.size).join(', ') + ': saved.'); },
      error: e => { this.busyId.set(null); this.error.set(e?.message ?? 'Could not save.'); },
    });
  }

  editCategory(c: CatalogueCategory | null, parentId = '') { this.newParent.set(parentId); this.editingCategory.set(c); this.categoryOpen.set(true); }
  editProduct(id: string | null) { this.editingProduct.set(id); this.productOpen.set(true); }

  changed(message: string) { this.loadCategories(); this.load(); this.notice.set(message); }
}
