import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/services/api.service';
import { LoaderComponent } from '../../shared/components/loader/loader.component';

export interface HomeSection { key: string; sortOrder: number; isVisible: boolean; background: string | null; boxSize: 'small' | 'medium' | 'large'; rows: number; campaignId: string | null; campaignTitle: string | null; }
interface OfferChoice { id: string; titleEn: string; status: string; }

export const SECTION_NAMES: Record<string, { name: string; hint: string }> = {
  SpecialOffer: { name: 'Special offer', hint: 'The offer you attach, with its products. Hidden until an offer is attached.' },
  BuyAgain: { name: 'Buy again', hint: 'What the customer bought before in this store.' },
  TodaysDeals: { name: 'Today’s deals', hint: 'Products on discount today. An attached offer limits it to that offer’s products.' },
  OnlyForYou: { name: 'Only for you', hint: 'Picks like what the customer buys. An attached offer limits it to that offer’s products.' },
};

/** Colours an administrator can pick with one click; any other colour can be typed or picked. */
export const BACKGROUND_PRESETS = ['#FFD400', '#6A1B9A', '#D81B60', '#1E88E5', '#2E7D32', '#EF6C00', '#141118'];

/** How Home's sections look for every customer in every store: order, on or off, background colour, box size, rows and an attached offer. */
@Component({
  selector: 'app-home-layout',
  standalone: true,
  imports: [CommonModule, FormsModule, LoaderComponent],
  template: `
    <section class="page">
      <header>
        <h2>Home layout</h2>
        <p class="muted">Choose how the sections on the Home screen look in the customer app, the same for every customer in every store. Move a section up or down, switch it off, and set its colour, box size, rows and an offer.</p>
      </header>
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
      <p class="notice" role="status" *ngIf="notice()">{{ notice() }}</p>
      <app-loader *ngIf="loading()" message="Loading…"></app-loader>
      <ng-container *ngIf="!loading() && sections().length">
        <article class="card" *ngFor="let s of sections(); let i = index" [class.off]="!s.isVisible">
          <div class="top">
            <span class="swatch" [style.background]="s.background || 'transparent'" [class.none]="!s.background"></span>
            <div class="name"><strong>{{ info(s.key).name }}</strong><small>{{ info(s.key).hint }}</small></div>
            <span class="move">
              <button type="button" class="act" [disabled]="i === 0" (click)="move(i, -1)" aria-label="Move up">▲</button>
              <button type="button" class="act" [disabled]="i === sections().length - 1" (click)="move(i, 1)" aria-label="Move down">▼</button>
            </span>
            <label class="check"><input type="checkbox" [(ngModel)]="s.isVisible" [name]="'v' + s.key" /> Show</label>
          </div>
          <div class="grid">
            <div class="field">Background
              <div class="presets">
                <button type="button" class="preset none" [class.on]="!s.background" (click)="s.background = null" title="Page colour" aria-label="Page colour">∅</button>
                <button type="button" class="preset" *ngFor="let c of presets" [style.background]="c" [class.on]="s.background === c" (click)="s.background = c" [attr.aria-label]="c"></button>
                <input type="color" [ngModel]="s.background || '#FFD400'" (ngModelChange)="s.background = $event.toUpperCase()" [name]="'c' + s.key" aria-label="Pick a colour" />
              </div>
            </div>
            <label>Box size
              <select [(ngModel)]="s.boxSize" [name]="'z' + s.key"><option value="small">Small</option><option value="medium">Medium</option><option value="large">Large</option></select>
            </label>
            <label>Rows
              <select [(ngModel)]="s.rows" [name]="'r' + s.key"><option [ngValue]="1">1 row</option><option [ngValue]="2">2 rows</option><option [ngValue]="3">3 rows</option></select>
            </label>
            <label *ngIf="s.key !== 'BuyAgain'">Attached offer
              <select [(ngModel)]="s.campaignId" [name]="'o' + s.key"><option [ngValue]="null">None</option><option *ngFor="let o of offers()" [ngValue]="o.id">{{ o.titleEn }}</option></select>
            </label>
          </div>
        </article>
        <div class="actions"><button type="button" class="primary" [disabled]="saving()" (click)="save()">{{ saving() ? 'Saving…' : 'Save' }}</button><button type="button" class="act" [disabled]="saving()" (click)="load()">Undo changes</button></div>
      </ng-container>
    </section>
  `,
  styles: [`
    .page{display:flex;flex-direction:column;gap:12px;max-width:900px}
    .card{background:var(--card,#fff);border:1px solid var(--border,#ececf0);border-radius:16px;padding:14px 16px;display:grid;gap:12px}
    .card.off{opacity:.6}
    .top{display:flex;align-items:center;gap:12px;flex-wrap:wrap}
    .swatch{width:28px;height:28px;border-radius:8px;border:1px solid var(--border,#ececf0);flex:none}
    .swatch.none{background:repeating-linear-gradient(45deg,#eee,#eee 4px,#fff 4px,#fff 8px)!important}
    .name{display:grid;flex:1;min-width:200px}
    .name small{color:var(--muted,#62606e)}
    .move{display:flex;gap:4px}
    .grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:12px;align-items:end}
    .grid label,.field{display:grid;gap:4px;font-weight:700;font-size:13px}
    .presets{display:flex;gap:6px;align-items:center;flex-wrap:wrap}
    .preset{width:26px;height:26px;border-radius:50%;border:2px solid transparent;outline:1px solid var(--border,#ccc);cursor:pointer;padding:0}
    .preset.on{border-color:#141118;outline-color:#141118}
    .preset.none{background:#fff;font-size:12px}
    input[type=color]{width:34px;height:28px;padding:0;border:0;background:none}
    .check{display:flex;gap:6px;align-items:center;font-weight:700}
    .actions{display:flex;gap:10px}
    .notice{color:#14a44d;font-weight:700}
    .error{color:#c42f1d;font-weight:700}
  `],
})
export class HomeLayoutComponent implements OnInit {
  private readonly api = inject(ApiService);

  readonly presets = BACKGROUND_PRESETS;
  readonly sections = signal<HomeSection[]>([]);
  readonly offers = signal<OfferChoice[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);
  readonly notice = signal<string | null>(null);

  info(key: string) { return SECTION_NAMES[key] ?? { name: key, hint: '' }; }

  ngOnInit() {
    this.api.get<OfferChoice[]>('/admin/campaigns').subscribe({
      next: r => this.offers.set((r.data ?? []).filter(o => o.status !== 'Cancelled')),
      error: () => {},
    });
    this.load();
  }

  load() {
    this.loading.set(true);
    this.notice.set(null);
    this.api.get<HomeSection[]>('/admin/home-sections').subscribe({
      next: r => { this.sections.set((r.data ?? []).map(s => ({ ...s }))); this.error.set(null); this.loading.set(false); },
      error: e => { this.error.set(e?.message ?? 'Could not load the layout.'); this.loading.set(false); },
    });
  }

  move(index: number, by: -1 | 1) {
    const list = [...this.sections()];
    const target = index + by;
    if (target < 0 || target >= list.length) return;
    [list[index], list[target]] = [list[target], list[index]];
    this.sections.set(list);
  }

  save() {
    this.saving.set(true);
    this.notice.set(null);
    const body = { sections: this.sections().map(s => ({ key: s.key, isVisible: s.isVisible, background: s.background, boxSize: s.boxSize, rows: s.rows, campaignId: s.campaignId })) };
    this.api.put<HomeSection[]>('/admin/home-sections', body).subscribe({
      next: r => { this.sections.set((r.data ?? []).map(s => ({ ...s }))); this.error.set(null); this.notice.set('Saved. Customers see it the next time they open Home.'); this.saving.set(false); },
      error: e => { this.error.set(e?.message ?? 'Could not save.'); this.saving.set(false); },
    });
  }
}
