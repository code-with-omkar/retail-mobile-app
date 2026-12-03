import { CommonModule } from '@angular/common';
import { Component, EventEmitter, Input, OnChanges, Output, SimpleChanges, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ApiService } from '../../core/services/api.service';
import { FileUploadComponent } from '../../shared/components/file-upload/file-upload.component';
import { SidePanelComponent } from '../../shared/components/side-panel/side-panel.component';
import { IMPORT_MAX_ROWS, ImportLine, ImportPlan, catalogueTemplate, findCategory, planImport } from './catalogue-import';
import { CatalogueCategory, CatalogueProduct, CatalogueProductPage, StockLine, StockLines, newSku } from './catalogue.types';

/** Categories, sub-categories, products and stock from one file: download the template, upload it, check what will happen, then save. */
@Component({
  selector: 'app-catalogue-upload',
  standalone: true,
  imports: [CommonModule, SidePanelComponent, FileUploadComponent],
  template: `
    <app-side-panel [wide]="true" [open]="open" title="Upload file" (closed)="close()">
      <p><strong>1. Download the template</strong>, fill one line per product size and save it from Excel as <b>CSV UTF-8</b>.</p>
      <button type="button" class="act" (click)="download()">Download template</button>
      <p><strong>2. Upload the filled file.</strong> <small>Up to {{ max }} lines. {{ storeId ? 'Stock is set for the chosen store.' : 'Choose a store first if the file has stock.' }}</small></p>
      <app-file-upload label="" [types]="[]" accept=".csv,text/csv" [maxBytes]="1048576" [busy]="running() || reading()" [removable]="false" (fileSelected)="read($event)"></app-file-upload>
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>

      <ng-container *ngIf="plan() as p">
        <p><strong>3. Check, then save.</strong> {{ good().length }} ready · {{ p.lines.length - good().length }} with a mistake (left out)</p>
        <p *ngIf="p.newCategories.length">New categories: {{ categoryNames() }}</p>
        <div class="preview">
          <table>
            <thead><tr><th>Line</th><th>Category</th><th>Product</th><th>Size</th><th>Price</th><th>Stock</th><th>What happens</th></tr></thead>
            <tbody>
              <tr *ngFor="let l of p.lines" [class.bad]="l.problems.length || results()[l.line]?.ok === false" [class.done]="results()[l.line]?.ok">
                <td>{{ l.line }}</td><td>{{ l.category }}{{ l.subCategory ? ' › ' + l.subCategory : '' }}</td><td>{{ l.product }}</td><td>{{ l.size }}</td><td>{{ l.price }}</td><td>{{ l.stock }}</td>
                <td>{{ results()[l.line]?.message ?? (l.problems.join('; ') || l.action) }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </ng-container>
      <div panelActions class="actions">
        <button type="button" class="act" (click)="close()">{{ finished() ? 'Done' : 'Cancel' }}</button>
        <button type="button" class="primary" *ngIf="plan() && !finished()" [disabled]="running() || !good().length" (click)="run()">{{ running() ? 'Saving…' : 'Save ' + good().length + ' line' + (good().length === 1 ? '' : 's') }}</button>
      </div>
    </app-side-panel>
  `,
  styles: [`
    p{margin:0;font-size:12px}
    small{color:var(--muted)}
    .preview{max-height:320px;overflow:auto;border:1px solid var(--line);border-radius:14px}
    table{width:100%;border-collapse:collapse;font-size:11px}
    th{position:sticky;top:0;background:var(--card);text-align:left;padding:8px;font-size:10px;text-transform:uppercase}
    td{border-top:1px solid var(--line);padding:7px 8px;vertical-align:top}
    tr.bad td:last-child{color:var(--danger);font-weight:700}
    tr.done td:last-child{color:var(--success);font-weight:700}
    .actions{display:flex;gap:10px}
    .act,.primary{justify-self:start;border:1px solid #D5CEF5;border-radius:999px;padding:9px 16px;font:800 11px 'Plus Jakarta Sans',sans-serif;background:var(--soft);color:var(--ink);cursor:pointer}
    .primary{background:var(--yellow);border-color:var(--yellow)}
    button:disabled{opacity:.45;cursor:default}
    .error{color:var(--danger);font-weight:700}
  `],
})
export class CatalogueUploadComponent implements OnChanges {
  @Input() open = false;
  @Input() categories: CatalogueCategory[] = [];
  @Input() storeId = '';
  @Input() isAdmin = false;
  @Output() closed = new EventEmitter<void>();
  @Output() changed = new EventEmitter<string>();

  private api = inject(ApiService);
  readonly max = IMPORT_MAX_ROWS;
  readonly plan = signal<ImportPlan | null>(null);
  readonly results = signal<Record<number, { ok: boolean; message: string }>>({});
  readonly reading = signal(false);
  readonly running = signal(false);
  readonly finished = signal(false);
  readonly error = signal<string | null>(null);

  ngOnChanges(changes: SimpleChanges) { if (changes['open'] && this.open) this.reset(); }

  private reset() { this.plan.set(null); this.results.set({}); this.reading.set(false); this.running.set(false); this.finished.set(false); this.error.set(null); }

  good() { return this.plan()?.lines.filter(l => !l.problems.length) ?? []; }
  categoryNames() { return this.plan()?.newCategories.map(c => (c.parent ? c.parent + ' › ' : '') + c.name).join(', ') ?? ''; }

  close() { if (!this.running()) this.closed.emit(); }

  download() {
    const link = document.createElement('a');
    link.href = URL.createObjectURL(new Blob([catalogueTemplate()], { type: 'text/csv;charset=utf-8' }));
    link.download = 'catalogue-template.csv';
    link.click();
    URL.revokeObjectURL(link.href);
  }

  async read(file: File) {
    this.reset();
    this.reading.set(true);
    try {
      const text = await file.text();
      const products = await this.allProducts();
      this.plan.set(planImport(text, { categories: this.categories, products, storeId: this.storeId, isAdmin: this.isAdmin }));
    } catch (e: any) {
      this.error.set(e?.message ?? 'Could not read the file.');
    }
    this.reading.set(false);
  }

  /** Every product the caller can see, to tell new ones from ones already there. */
  private async allProducts(): Promise<CatalogueProduct[]> {
    const all: CatalogueProduct[] = [];
    for (let page = 1; ; page++) {
      const r = await firstValueFrom(this.api.get<CatalogueProductPage>('/admin/catalog/products', { params: { page, pageSize: 100 } }));
      const items = r.data?.items ?? [];
      all.push(...items);
      if (!items.length || all.length >= (r.data?.totalCount ?? 0)) return all;
    }
  }

  /** One call at a time: categories first, then each line. What fails is said on its line and the rest go on. */
  async run() {
    const plan = this.plan();
    if (!plan || this.running()) return;
    this.running.set(true); this.error.set(null);
    const categories = [...this.categories];
    for (const wanted of plan.newCategories) {
      try {
        const parent = wanted.parent ? findCategory(categories, wanted.parent, '') : undefined;
        const made = await firstValueFrom(this.api.post<CatalogueCategory>('/admin/catalog/categories', { name: wanted.name, parentCategoryId: parent?.id ?? null, isActive: true, storeId: this.storeId || null }));
        categories.push(made.data!);
      } catch (e: any) {
        this.error.set(`Category ${wanted.name}: ${e?.message ?? 'not added'}`);
      }
    }

    const made = new Map<string, CatalogueProduct>();
    for (const line of this.good()) {
      try {
        const message = await this.save(line, categories, made);
        this.results.set({ ...this.results(), [line.line]: { ok: true, message } });
      } catch (e: any) {
        this.results.set({ ...this.results(), [line.line]: { ok: false, message: e?.message ?? 'Could not save.' } });
      }
    }
    this.running.set(false); this.finished.set(true);
    this.changed.emit('File uploaded.');
  }

  /** What the store has for this size now. */
  private async current(product: string, variantId: string): Promise<StockLine | undefined> {
    const r = await firstValueFrom(this.api.get<StockLines>('/stock/paged', { params: { storeId: this.storeId, search: product, page: 1, pageSize: 100 } }));
    return r.data?.items.find(row => row.variantId === variantId);
  }

  private async save(line: ImportLine, categories: CatalogueCategory[], made: Map<string, CatalogueProduct>): Promise<string> {
    const home = findCategory(categories, line.subCategory || line.category, line.subCategory ? line.category : '');
    if (!home) throw new Error('Its category could not be added.');
    const key = home.id + '|' + line.product.toLowerCase();
    // A second size of a product made a few lines up is added to it.
    let product = made.get(key);
    const productId = product?.id ?? line.productId;
    let variantId = line.variantId;
    let message = 'Updated';
    if (!variantId && !productId) {
      const r = await firstValueFrom(this.api.post<CatalogueProduct>('/admin/catalog/products', { sku: newSku(), name: line.product, description: line.description, categoryId: home.id, unitOfMeasure: line.size, price: line.price, mrp: line.mrp, storeId: this.storeId || null }));
      product = r.data!;
      made.set(key, product);
      variantId = product.variants[0].id;
      message = 'Product added';
    } else if (!variantId) {
      const r = await firstValueFrom(this.api.post<CatalogueProduct>(`/admin/catalog/products/${productId}/variants`, { sku: newSku(), label: line.size, price: line.price, mrp: line.mrp, sortOrder: 0, isActive: true }));
      variantId = r.data!.variants.find(v => v.label.toLowerCase() === line.size.toLowerCase())!.id;
      message = 'Size added';
    }

    if (this.storeId && (line.stock !== null || line.variantId)) {
      // What the file leaves blank stays as it is. A price on a line that was already there is this store's own price.
      const now = line.variantId ? await this.current(line.product, line.variantId) : undefined;
      const ownPrice = line.variantId && line.price !== null ? (line.price === now?.basePrice ? null : line.price) : now?.priceOverride ?? null;
      await firstValueFrom(this.api.put('/stock/' + variantId + '?storeId=' + this.storeId, { carried: true, available: line.stock ?? now?.available ?? 0, reorderThreshold: now?.reorderThreshold ?? 5, priceOverride: ownPrice }));
      message += line.stock === null ? '' : ', stock set';
    }
    return message;
  }
}
