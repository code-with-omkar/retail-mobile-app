import { AuthService } from '../../core/services/auth.service';
import { StoreSetupComponent } from './store-setup.component';
import { RouterLink } from '@angular/router';
import { LoaderComponent } from '../../shared/components/loader/loader.component';
import { FilterLayoutComponent } from '../../shared/components/filter-layout/filter-layout.component';
import { FilterGroup, Selection, facets, filterState } from '../../shared/components/filter-layout/filter-state';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/services/api.service';
import { Store } from '../../core/models/domain.model';
import { IconComponent } from '../../shared/components/icon/icon.component';
import { areaOf } from '../../shared/utils/stores';

interface PlacementBid { storeId: string; pincode: string; weekStart: string; status: string; }

/** The shops in the caller's scope as cards: where each is, how far it delivers, whether it is open for business and its paid placement. */
@Component({
  selector: 'app-stores',
  standalone: true,
  imports: [CommonModule, FormsModule, IconComponent, FilterLayoutComponent, LoaderComponent, StoreSetupComponent, RouterLink],
  template: `
    <section class="page">
      <header>
        <div>
          <h2>Stores</h2>
          <p class="muted">{{ stores().length }} in your scope · {{ activeCount() }} active</p>
        </div>
        <div class="head-actions">
          <ng-container *ngIf="isAdmin()">
            <a class="act" routerLink="/delivery-times">Default delivery times</a>
            <a class="act" routerLink="/commission">Default commission</a>
          </ng-container>
          <a class="act" routerLink="/placement">Paid placement</a>
          <button type="button" class="primary" *ngIf="isAdmin()" (click)="edit(null)">＋ New store</button>
        </div>
      </header>

      <app-filter-layout [fill]="true" [groups]="groups()" [selected]="filters.selected()" (selectedChange)="onFilters($event)" (cleared)="clearFilters()">
        <input filterSearch type="search" name="search" aria-label="Search" placeholder="Name or address" [value]="search()" (input)="search.set($any($event.target).value)" />
        <app-loader *ngIf="loading()" message="Loading stores…"></app-loader>
        <p *ngIf="error()" class="error" role="alert">{{ error() }}</p>
        <p *ngIf="notice()" class="notice" role="status">{{ notice() }}</p>
        <p *ngIf="!loading() && !error() && stores().length === 0" class="empty">No stores found.</p>
        <p *ngIf="stores().length && !shown().length" class="empty">No store matches your search.</p>

        <div class="list">
          <article *ngFor="let store of shown(); let i = index">
            <div class="top">
              <div class="avatar" [ngClass]="'t' + (i % 4)">{{ store.name.charAt(0).toUpperCase() }}</div>
              <div class="info"><strong>{{ store.name }}</strong><span class="pill" [class.active]="store.isActive">{{ store.isActive ? 'Active' : 'Inactive' }}</span></div>
              <span class="number">#{{ i + 1 }}</span>
            </div>
            <p class="address"><app-icon name="store" [size]="15"></app-icon>{{ store.address }}</p>
            <div class="facts">
              <span *ngIf="store.serviceRadiusKm"><app-icon name="clock" [size]="14"></app-icon>Delivers within {{ store.serviceRadiusKm }} km</span>
              <span class="area">{{ areaName(store) }}</span>
              <span *ngIf="store.code">Code {{ store.code }}</span>
              <span *ngIf="store.phoneNumber">{{ store.phoneNumber }}</span>
            </div>
            <div class="placement" [class.on]="placementOf(store.id).sponsored">
              <app-icon name="up" [size]="14"></app-icon><span>{{ placementOf(store.id).text }}</span>
              <a routerLink="/placement" [queryParams]="{ store: store.id }">Placement</a>
            </div>
            <div class="foot">
              <a class="act" *ngIf="store.latitude && store.longitude" [href]="mapLink(store)" target="_blank" rel="noopener noreferrer">Open map</a>
              <button type="button" class="act" *ngIf="isAdmin()" (click)="edit(store)">Edit</button>
            </div>
          </article>
        </div>
      </app-filter-layout>

      <app-store-setup [open]="panelOpen()" [store]="editing()" (closed)="panelOpen.set(false)" (changed)="saved($event)"></app-store-setup>
    </section>
  `,
  styles: [`
    :host{display:flex;flex-direction:column;color:var(--ink)}
    .page{max-width:1280px;width:100%;flex:1;min-height:0;display:flex;flex-direction:column;gap:14px}
    header{display:flex;justify-content:space-between;align-items:flex-end;gap:16px;flex-wrap:wrap}
    h2{font-family:var(--display);font-size:28px;letter-spacing:-1px;margin:0 0 4px}
    .muted{color:var(--muted);font-size:12px;margin:0}
    .filters{display:flex;gap:10px;flex-wrap:wrap}
    label{display:grid;gap:4px;font-size:11px;font-weight:700;color:var(--muted)}
    input,select{border:1.5px solid #D9D7DF;border-radius:12px;padding:9px 12px;font:inherit;font-size:12px;background:#fff;color:var(--ink)}
    input:not([type=checkbox]){min-width:220px}
    .error{color:var(--danger);font-weight:700;font-size:12px}
    .empty{color:var(--muted);font-size:12px}
    .list{flex:1;min-height:0;overflow-y:auto;align-content:start;padding:4px 6px 12px 2px;display:grid;grid-template-columns:repeat(auto-fill,minmax(290px,1fr));grid-auto-rows:max-content;gap:14px}
    article{background:#fff;border:1px solid var(--line);border-radius:20px;padding:18px;display:grid;gap:12px;align-content:start;transition:box-shadow .15s ease,transform .15s ease}
    article:hover{box-shadow:0 14px 34px rgba(40,24,90,.10);transform:translateY(-2px)}
    .top{display:flex;align-items:center;gap:12px}
    .avatar{width:46px;height:46px;border-radius:15px;display:grid;place-items:center;font-family:var(--display);font-weight:800;font-size:18px;flex-shrink:0}
    .t0{background:#FFF1A8}.t1{background:#D9F7E3}.t2{background:#EEEAFF}.t3{background:#FFE3EF}
    .info{flex:1;min-width:0;display:grid;gap:4px;justify-items:start}
    .info strong{font-size:14px;font-weight:800}
    .number{color:var(--muted);font-size:11px;font-weight:700;align-self:flex-start}
    .pill{padding:2px 10px;border-radius:999px;font-size:10px;font-weight:800;background:var(--line);color:var(--muted)}
    .pill.active{background:#E3F7EA;color:var(--success)}
    .address{display:flex;gap:8px;margin:0;color:var(--muted);font-size:12px;line-height:1.5}
    .facts{display:flex;gap:8px;flex-wrap:wrap;border-top:1px dashed var(--line);padding-top:12px}
    .facts span,.facts a{display:inline-flex;gap:6px;align-items:center;background:var(--card);border-radius:999px;padding:5px 11px;font-size:11px;font-weight:700;color:var(--ink);text-decoration:none}
    .facts a{background:var(--soft)}
    .list>article{display:flex;flex-direction:column;gap:12px}
    .list>article .address{min-height:36px}
    .list>article .facts{min-height:44px;align-content:flex-start}
    .foot{display:flex;gap:10px;justify-content:flex-end;margin-top:auto}
    .head-actions{display:flex;gap:10px;flex-wrap:wrap;align-items:center}
    .head-actions a{text-decoration:none}
    .placement{display:flex;gap:8px;align-items:center;font-size:11px;font-weight:700;color:var(--muted);background:var(--card);border-radius:12px;padding:8px 11px}
    .placement.on{background:#E3F7EA;color:var(--success)}
    .placement span{flex:1}
    .placement a{color:var(--ink);font-weight:800}
  `],
})
export class StoresComponent implements OnInit {
  private api = inject(ApiService);
  readonly stores = signal<Store[]>([]);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly search = signal('');
  readonly filters = filterState('stores');
  areaName(store: Store) { return areaOf(store.address); }
  readonly activeCount = computed(() => this.stores().filter(store => store.isActive).length);
  private readonly found = computed(() => {
    const text = this.search().trim().toLowerCase();
    const searched = this.stores().filter(store => !text || store.name.toLowerCase().includes(text) || (store.address ?? '').toLowerCase().includes(text));
    return facets<Store>(searched, this.filters.selected(), { area: store => areaOf(store.address), status: store => (store.isActive ? 'active' : 'inactive') });
  });
  readonly shown = computed(() => this.found().shown);
  readonly groups = computed<FilterGroup[]>(() => {
    const found = this.found();
    const areas = [...new Set(this.stores().map(store => areaOf(store.address)))].sort((a, b) => a.localeCompare(b));
    return [
      { key: 'area', label: 'Area', options: areas.map(a => ({ value: a, label: a, count: found.count('area', a) })) },
      { key: 'status', label: 'Status', options: [['active', 'Active'], ['inactive', 'Inactive']].map(([value, label]) => ({ value, label, count: found.count('status', value) })) },
    ];
  });
  onFilters(next: Selection) { this.filters.set(next); }
  clearFilters() { this.filters.clear(); this.search.set(''); }

  private auth = inject(AuthService, { optional: true });
  isAdmin() { return !!this.auth?.isAdmin?.(); }

  readonly panelOpen = signal(false);
  readonly editing = signal<Store | null>(null);
  readonly notice = signal<string | null>(null);
  private readonly bids = signal<PlacementBid[]>([]);

  edit(store: Store | null) {
    this.editing.set(store);
    this.notice.set(null); this.panelOpen.set(true);
  }

  saved(message: string) { this.notice.set(message); this.load(); }

  /** The store's paid placement in a few words: the week it leads, a bid still to be paid, or none. */
  placementOf(storeId: string): { text: string; sponsored: boolean } {
    // A week that started less than seven days ago is still running.
    const since = Date.now() - 7 * 24 * 60 * 60 * 1000;
    const mine = this.bids().filter(b => b.storeId === storeId && new Date(b.weekStart).getTime() > since).sort((a, b) => a.weekStart.localeCompare(b.weekStart));
    const leading = mine.find(b => b.status === 'Leading');
    if (leading) return { text: 'Sponsored in ' + leading.pincode + ', week of ' + new Date(leading.weekStart).toLocaleDateString('en-IN', { day: 'numeric', month: 'short' }), sponsored: true };
    const unpaid = mine.find(b => b.status === 'AwaitingPayment');
    return { text: unpaid ? 'Bid for ' + unpaid.pincode + ' awaits payment' : 'Not sponsored', sponsored: false };
  }

  mapLink(store: { latitude: number | null; longitude: number | null } | Store) { return `https://www.google.com/maps/search/?api=1&query=${store.latitude},${store.longitude}`; }

  ngOnInit() {
    this.loading.set(true); this.load();
    this.api.get<PlacementBid[]>('/placement/bids').subscribe({ next: r => this.bids.set(Array.isArray(r.data) ? r.data : []), error: () => {} });
  }

  load() {
    // an administrator also sees the closed stores
    this.api.get<Store[]>(this.isAdmin() ? '/admin/stores' : '/stores').subscribe({
      next: r => { this.stores.set([...(r.data ?? [])].sort((a, b) => a.name.localeCompare(b.name))); this.loading.set(false); },
      error: e => { this.error.set(e.message ?? 'Unable to load stores'); this.loading.set(false); },
    });
  }
}
