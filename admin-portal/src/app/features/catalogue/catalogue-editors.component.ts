import { CommonModule } from '@angular/common';
import { Component, EventEmitter, Input, OnChanges, Output, SimpleChanges, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Observable, catchError, of, switchMap, throwError } from 'rxjs';
import { ApiService } from '../../core/services/api.service';
import { ConfigService } from '../../core/services/config.service';
import { FileUploadComponent } from '../../shared/components/file-upload/file-upload.component';
import { SidePanelComponent } from '../../shared/components/side-panel/side-panel.component';
import { CatalogueCategory, CatalogueProduct, CatalogueVariant, CategoryBranch, branches, mediaUrl, newSku } from './catalogue.types';

const FORM_STYLES = `
  label{display:grid;gap:4px;font-size:11px;font-weight:700}
  label.check{display:flex;gap:10px;align-items:center;font-size:13px}
  input:not([type=checkbox]):not([type=file]),select,textarea{width:100%;box-sizing:border-box;border:1.5px solid #D9D7DF;border-radius:12px;padding:8px 10px;font:inherit;font-size:13px;background:#fff;color:var(--ink)}
  input[type=checkbox]{width:18px;height:18px;margin:0;flex:none}
  .pair{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px}
  .size{display:grid;grid-template-columns:1.4fr 1fr 1fr auto;gap:8px;align-items:end}
  h4{margin:6px 0 0;font-size:13px}
  .actions{display:flex;gap:10px}
  .primary,.act{border-radius:999px;font:800 11px 'Plus Jakarta Sans',sans-serif;cursor:pointer;color:var(--ink)}
  .primary{border:1px solid var(--yellow);background:var(--yellow);padding:10px 18px}
  .act{border:1px solid #D5CEF5;background:var(--soft);padding:9px 14px}
  .act.ghost{background:#fff;border-color:#D9D7DF}
  button:disabled{opacity:.5;cursor:default}
  .error{color:var(--danger);font-weight:700;font-size:12px;margin:0}
  .notice{color:var(--success);font-weight:700;font-size:12px;margin:0}
  small{color:var(--muted)}
`;

const upload = (file: File) => { const data = new FormData(); data.append('file', file); return data; };

/** Add or change a category or sub-category. */
@Component({
  selector: 'app-category-editor',
  standalone: true,
  imports: [CommonModule, FormsModule, SidePanelComponent, FileUploadComponent],
  template: `
    <app-side-panel [open]="open" [title]="category ? 'Edit ' + category.name : 'New category'" (closed)="closed.emit()">
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
      <label>Name<input name="categoryName" maxlength="60" [(ngModel)]="name" /></label>
      <label>Inside
        <select name="categoryParent" [(ngModel)]="parentId"><option value="">Nothing (a main category)</option><option *ngFor="let c of parents()" [value]="c.id">{{ c.name }}</option></select>
        <small>Choose a category to make this a sub-category of it.</small></label>
      <app-file-upload label="Picture (optional)" [previewUrl]="preview" [busy]="busy()" [removable]="false" (fileSelected)="pick($event)"></app-file-upload>
      <label class="check" *ngIf="category"><input type="checkbox" name="categoryActive" [(ngModel)]="isActive" /> Shown to customers</label>
      <div panelActions class="actions">
        <button type="button" class="act ghost" (click)="closed.emit()">Cancel</button>
        <button type="button" class="primary" [disabled]="busy()" (click)="save()">{{ busy() ? 'Saving…' : 'Save category' }}</button>
      </div>
    </app-side-panel>
  `,
  styles: [FORM_STYLES],
})
export class CategoryEditorComponent implements OnChanges {
  @Input() open = false;
  @Input() category: CatalogueCategory | null = null;
  @Input() categories: CatalogueCategory[] = [];
  /** For a new sub-category: the category it goes in. */
  @Input() startParentId = '';
  /** The store a new category belongs to; empty for a shared one. */
  @Input() storeId = '';
  @Output() closed = new EventEmitter<void>();
  @Output() changed = new EventEmitter<string>();

  private api = inject(ApiService);
  private config = inject(ConfigService);

  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  name = '';
  parentId = '';
  isActive = true;
  preview: string | null = null;
  private file: File | null = null;
  private savedId: string | null = null;

  ngOnChanges(changes: SimpleChanges) {
    if (!(changes['open'] || changes['category']) || !this.open) return;
    const c = this.category;
    this.name = c?.name ?? ''; this.parentId = c ? c.parentCategoryId ?? '' : this.startParentId; this.isActive = c?.isActive ?? true;
    this.preview = c?.imageUrl ? mediaUrl(this.config.getBaseUrl(), c.imageUrl) : null;
    this.file = null; this.savedId = c?.id ?? null;
    this.error.set(null); this.busy.set(false);
  }

  parents() { return branches(this.categories).map(b => b.category).filter(c => c.id !== this.category?.id); }

  pick(file: File) { this.file = file; this.preview = URL.createObjectURL(file); }

  save() {
    if (this.busy()) return;
    if (!this.name.trim()) { this.error.set('Give the category a name.'); return; }
    const body = { name: this.name.trim(), parentCategoryId: this.parentId || null, isActive: this.isActive, storeId: this.storeId || null };
    this.busy.set(true); this.error.set(null);
    const call = this.savedId ? this.api.put<CatalogueCategory>('/admin/catalog/categories/' + this.savedId, body) : this.api.post<CatalogueCategory>('/admin/catalog/categories', body);
    call.pipe(switchMap(r => {
      this.savedId = r.data?.id ?? this.savedId;
      return this.file && this.savedId ? this.api.post('/admin/catalog/categories/' + this.savedId + '/image', upload(this.file)) : of(r);
    })).subscribe({
      next: () => { this.busy.set(false); this.changed.emit('Category saved.'); this.closed.emit(); },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not save the category.'); },
    });
  }
}

/** The short new-product form, and the change form for one that exists (details, picture and sizes). */
@Component({
  selector: 'app-product-editor',
  standalone: true,
  imports: [CommonModule, FormsModule, SidePanelComponent, FileUploadComponent],
  template: `
    <app-side-panel [open]="open" [title]="product() ? 'Edit ' + product()!.name : 'New product'" (closed)="closed.emit()">
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
      <p class="notice" role="status" *ngIf="notice()">{{ notice() }}</p>
      <app-file-upload label="Photo" [previewUrl]="preview" [busy]="busy()" [removable]="false" (fileSelected)="pick($event)"></app-file-upload>
      <label>Product name<input name="productName" maxlength="160" [(ngModel)]="name" /></label>
      <label>Category
        <select name="productCategory" [(ngModel)]="categoryId">
          <option value="">Choose a category</option>
          <ng-container *ngFor="let b of tree"><option [value]="b.category.id">{{ b.category.name }}</option><option *ngFor="let s of b.subs" [value]="s.id">{{ b.category.name }} › {{ s.name }}</option></ng-container>
        </select></label>

      <ng-container *ngIf="!product()">
        <div class="pair">
          <label>Size<input name="size" maxlength="32" [(ngModel)]="size" placeholder="500 g" /></label>
          <label>Price (₹)<input type="number" name="price" min="0.01" step="0.01" [(ngModel)]="price" /></label>
          <label>MRP (optional)<input type="number" name="mrp" min="0.01" step="0.01" [(ngModel)]="mrp" /></label>
          <label *ngIf="storeId">Opening stock<input type="number" name="opening" min="0" step="1" [(ngModel)]="opening" /></label>
        </div>
      </ng-container>
      <label>Description (optional)<textarea name="description" rows="2" maxlength="2000" [(ngModel)]="description"></textarea></label>

      <ng-container *ngIf="product() as p">
        <label class="check"><input type="checkbox" name="productActive" [(ngModel)]="isActive" /> On sale</label>
        <h4>Sizes and prices</h4>
        <div class="size" *ngFor="let v of sizes">
          <label>Size<input [name]="'l' + v.id" maxlength="40" [(ngModel)]="v.label" /></label>
          <label>Price (₹)<input type="number" [name]="'p' + v.id" [(ngModel)]="v.price" /></label>
          <label>MRP<input type="number" [name]="'m' + v.id" [(ngModel)]="v.mrp" /></label>
          <button type="button" class="act" [disabled]="busy()" (click)="saveSize(v)">Save size</button>
        </div>
        <div class="size">
          <label>New size<input name="newLabel" maxlength="40" [(ngModel)]="size" /></label>
          <label>Price (₹)<input type="number" name="newPrice" [(ngModel)]="price" /></label>
          <label>MRP<input type="number" name="newMrp" [(ngModel)]="mrp" /></label>
          <button type="button" class="act" [disabled]="busy()" (click)="addSize()">Add size</button>
        </div>
      </ng-container>

      <div panelActions class="actions">
        <button type="button" class="act ghost" (click)="closed.emit()">Close</button>
        <button type="button" class="primary" [disabled]="busy()" (click)="save()">{{ busy() ? 'Saving…' : 'Save product' }}</button>
      </div>
    </app-side-panel>
  `,
  styles: [FORM_STYLES],
})
export class ProductEditorComponent implements OnChanges {
  @Input() open = false;
  /** Null for a new product. */
  @Input() productId: string | null = null;
  @Input() categories: CatalogueCategory[] = [];
  /** The category chosen on the screen, for a new product. */
  @Input() startCategoryId = '';
  /** The store whose stock a new product starts in; also its owner when a manager adds it. */
  @Input() storeId = '';
  @Output() closed = new EventEmitter<void>();
  @Output() changed = new EventEmitter<string>();

  private api = inject(ApiService);
  private config = inject(ConfigService);

  readonly product = signal<CatalogueProduct | null>(null);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly notice = signal<string | null>(null);
  name = ''; categoryId = ''; description = ''; size = ''; isActive = true;
  price: number | null = null; mrp: number | null = null; opening: number | null = null;
  sizes: CatalogueVariant[] = [];
  preview: string | null = null;
  private file: File | null = null;
  /** Kept, not worked out in the template: rebuilding the options on every refresh never lets the page settle. */
  tree: CategoryBranch[] = [];

  ngOnChanges(changes: SimpleChanges) {
    if (changes['categories']) this.listCategories();
    if (!(changes['open'] || changes['productId']) || !this.open) return;
    this.reset();
    if (this.productId) {
      this.api.get<CatalogueProduct>('/admin/catalog/products/' + this.productId).subscribe({
        next: r => r.data && this.show(r.data),
        error: e => this.error.set(e?.message ?? 'Could not load the product.'),
      });
    }
  }

  private reset() {
    this.product.set(null); this.busy.set(false); this.error.set(null); this.notice.set(null);
    this.name = ''; this.description = ''; this.size = ''; this.isActive = true; this.categoryId = this.startCategoryId;
    this.price = this.mrp = this.opening = null; this.sizes = []; this.preview = null; this.file = null;
  }

  private show(p: CatalogueProduct) {
    this.product.set(p);
    this.name = p.name; this.categoryId = p.categoryId; this.description = p.description; this.isActive = p.isActive;
    this.sizes = p.variants.map(v => ({ ...v }));
    this.size = ''; this.price = this.mrp = null;
    this.preview = p.imageUrl ? mediaUrl(this.config.getBaseUrl(), p.imageUrl) : null;
    this.listCategories();
  }

  private listCategories() { this.tree = branches(this.categories.filter(c => c.isActive || c.id === this.categoryId)); }

  pick(file: File) { this.file = file; this.preview = URL.createObjectURL(file); }

  save() {
    if (this.busy()) return;
    const existing = this.product();
    if (!this.name.trim() || !this.categoryId) { this.error.set('Give the product a name and a category.'); return; }
    if (!existing && (!this.size.trim() || !this.price || this.price <= 0)) { this.error.set('Give the size and a price above 0.'); return; }

    this.busy.set(true); this.error.set(null); this.notice.set(null);
    const call: Observable<unknown> = existing ? this.update(existing) : this.create();
    call.subscribe({
      next: () => { this.busy.set(false); this.changed.emit('Product saved.'); this.closed.emit(); },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not save the product.'); },
    });
  }

  private picture(id: string): Observable<unknown> {
    return this.file ? this.api.post('/admin/catalog/products/' + id + '/image', upload(this.file)) : of(null);
  }

  private update(p: CatalogueProduct): Observable<unknown> {
    const body = { name: this.name.trim(), description: this.description.trim(), categoryId: this.categoryId, unitOfMeasure: p.unitOfMeasure, isActive: this.isActive };
    return this.api.put('/admin/catalog/products/' + p.id, body).pipe(switchMap(() => this.picture(p.id)));
  }

  /** The product first; then its photo and opening stock. Once it exists, a retry changes it instead of adding it again. */
  private create(): Observable<unknown> {
    const body = { sku: newSku(), name: this.name.trim(), description: this.description.trim(), categoryId: this.categoryId, unitOfMeasure: this.size.trim(), price: Number(this.price), mrp: this.mrp ? Number(this.mrp) : null, storeId: this.storeId || null };
    const opening = Number(this.opening) || 0;
    return this.api.post<CatalogueProduct>('/admin/catalog/products', body).pipe(switchMap(r => {
      const made = r.data!;
      const file = this.file;
      this.show(made);
      this.file = file;
      this.changed.emit('Product added.');
      const stock: Observable<unknown> = this.storeId
        ? this.api.put('/stock/' + made.variants[0].id + '?storeId=' + this.storeId, { carried: true, available: opening, reorderThreshold: 5, priceOverride: null })
        : of(null);
      return stock.pipe(
        switchMap(() => this.picture(made.id)),
        catchError(e => throwError(() => ({ message: 'The product was added, but not everything with it: ' + (e?.message ?? 'try again.') }))),
      );
    }));
  }

  saveSize(v: CatalogueVariant) {
    const p = this.product();
    if (!p || this.busy()) return;
    this.sizeCall(this.api.put<CatalogueProduct>(`/admin/catalog/products/${p.id}/variants/${v.id}`, { sku: v.sku, label: v.label.trim(), price: Number(v.price), mrp: v.mrp ? Number(v.mrp) : null, sortOrder: v.sortOrder, isActive: v.isActive }), 'Size saved.');
  }

  addSize() {
    const p = this.product();
    if (!p || this.busy()) return;
    if (!this.size.trim() || !this.price) { this.error.set('Give the new size and its price.'); return; }
    this.sizeCall(this.api.post<CatalogueProduct>(`/admin/catalog/products/${p.id}/variants`, { sku: newSku(), label: this.size.trim(), price: Number(this.price), mrp: this.mrp ? Number(this.mrp) : null, sortOrder: p.variants.length, isActive: true }), 'Size added.');
  }

  private sizeCall(call: Observable<{ data?: CatalogueProduct }>, done: string) {
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    call.subscribe({
      next: r => { this.busy.set(false); this.notice.set(done); if (r.data) this.show(r.data); this.changed.emit(done); },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not save the size.'); },
    });
  }
}
