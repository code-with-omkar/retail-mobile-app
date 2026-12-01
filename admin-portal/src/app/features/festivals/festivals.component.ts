import { AnimationFieldComponent } from '../../shared/components/animation-field/animation-field.component';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/services/api.service';
import { ConfigService } from '../../core/services/config.service';
import { CellDirective, DataColumn, DataTableComponent } from '../../shared/components/data-table/data-table.component';
import { FileUploadComponent } from '../../shared/components/file-upload/file-upload.component';
import { FilterLayoutComponent } from '../../shared/components/filter-layout/filter-layout.component';
import { FilterGroup, Selection, facets, filterState } from '../../shared/components/filter-layout/filter-state';
import { LoaderComponent } from '../../shared/components/loader/loader.component';
import { DEFAULT_PAGE_SIZE, PaginationComponent, pageCount } from '../../shared/components/pagination/pagination.component';
import { SidePanelComponent } from '../../shared/components/side-panel/side-panel.component';
import { FestivalPreviewComponent } from './festival-preview.component';
import { EFFECTS, Festival, FestivalForm, MAX_DAYS, PRESETS, contrast, dayCount, emptyForm, isColor } from './festival.model';

/**
 * The festival calendar: when each festival runs and how the customer app looks while it does. Only a published festival is shown to
 * customers, and two published festivals cannot share a day. The server enforces every rule; this screen says so before it is sent.
 */
@Component({
  selector: 'app-festivals',
  standalone: true,
  imports: [CommonModule, FormsModule, FestivalPreviewComponent, FileUploadComponent, DataTableComponent, CellDirective, PaginationComponent, LoaderComponent, FilterLayoutComponent, SidePanelComponent, AnimationFieldComponent],
  template: `
    <section class="page">
      <div class="top"><div><h2>Festivals</h2>
      <p class="muted">When each festival runs and how the customer app looks on those days. Customers see published festivals only.</p></div><div class="top-actions"><button type="button" class="primary" (click)="startNew()">＋ New festival</button></div></div>
      <p *ngIf="error() && !open()" class="error" role="alert">{{ error() }}</p>
      <p *ngIf="notice()" class="notice" role="status">{{ notice() }}</p>

      <app-filter-layout [fill]="true" [groups]="groups()" [selected]="filters.selected()" (selectedChange)="onFilters($event)" (cleared)="clearFilters()">
        <app-loader *ngIf="loading()" message="Loading festivals…"></app-loader>
        <p *ngIf="!loading() && festivals().length === 0">No festivals yet.</p>
        <ng-container *ngIf="festivals().length">
          <app-data-table [columns]="columns" [rows]="pageRows()" [startIndex]="(shownPage() - 1) * pageSize()" [activeId]="editing()?.id ?? null" minWidth="860px">
            <ng-template appCell="festival" let-f><strong>{{ f.nameEnglish }}</strong><small lang="mr">{{ f.nameMarathi }}</small></ng-template>
            <ng-template appCell="dates" let-f>{{ f.startDate | date:'d MMM y' }}<small *ngIf="f.endDate !== f.startDate">to {{ f.endDate | date:'d MMM y' }}</small><small>{{ days(f.startDate, f.endDate) }}</small></ng-template>
            <ng-template appCell="look" let-f><span class="look" [style.background]="f.backgroundColor" [style.color]="f.textColor">Aa<i [style.background]="f.accentColor"></i></span><small *ngIf="f.effect !== 'none'">{{ effectName(f.effect) }}</small><small *ngIf="f.imageUrl">Own picture</small><small class="warn" *ngFor="let w of f.warnings">{{ w }}</small></ng-template>
            <ng-template appCell="status" let-f><span class="badge" [ngClass]="'badge-' + f.status.toLowerCase()">{{ statusName(f.status) }}</span><small>{{ f.when }}</small></ng-template>
            <ng-template appCell="action" let-f><span class="actions">
              <button class="act" [disabled]="busy()" (click)="edit(f)">Edit</button>
              <button class="act" *ngIf="f.status !== 'Published' && f.when !== 'Past'" [disabled]="busy()" (click)="publish(f)">Publish</button>
              <button class="act" *ngIf="f.status === 'Published'" [disabled]="busy()" (click)="switchOff(f)">Switch off</button>
              <button class="act" [disabled]="busy()" (click)="copy(f)">Copy to next year</button>
              <button class="act remove" *ngIf="f.status === 'Draft'" [disabled]="busy()" (click)="remove(f)">Delete</button></span></ng-template>
          </app-data-table>
          <app-pagination [page]="shownPage()" [pageSize]="pageSize()" [total]="shown().length" (pageChange)="page.set($event)" (pageSizeChange)="pageSize.set($event)"></app-pagination>
        </ng-container>
      </app-filter-layout>

      <app-side-panel [wide]="true" [open]="open()" [title]="editing() ? 'Edit ' + editing()!.nameEnglish : 'New festival'" (closed)="close()">
        <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
        <div class="with-preview">
          <form class="card" (ngSubmit)="save(false)">
            <fieldset>
              <legend>Ready look</legend>
              <div class="design-grid" role="radiogroup" aria-label="Ready look">
                <button type="button" class="design-tile" role="radio" *ngFor="let p of presets" [attr.aria-checked]="isPreset(p.key)" [class.on]="isPreset(p.key)" (click)="usePreset(p.key)"><span class="swatch" [style.background]="p.bg"></span>{{ p.name }}</button>
              </div>
              <p class="hint">Picking one fills the colours, drawing and falling effect, and the names if they are empty. Change anything afterwards.</p>
            </fieldset>
            <div class="grid">
              <label>Name in English<input name="nameEnglish" [(ngModel)]="form.nameEnglish" maxlength="60" required placeholder="e.g. Christmas" /></label>
              <label>Name in Marathi<input name="nameMarathi" lang="mr" [(ngModel)]="form.nameMarathi" maxlength="60" required placeholder="उदा. ख्रिसमस" /></label>
              <label>Starts<input type="date" name="startDate" [ngModel]="form.startDate" (ngModelChange)="setStart($event)" required /></label>
              <label>Ends (this day included)<input type="date" name="endDate" [(ngModel)]="form.endDate" [min]="form.startDate" required /></label>
            </div>
            <p class="hint" *ngIf="days(form.startDate, form.endDate) as length">Runs for {{ length }}.</p>
            <p class="warn" *ngIf="clash() as other">{{ other.nameEnglish }} is published for some of these days. Both cannot be published.</p>
            <div class="grid">
              <label>Greeting in English (optional)<input name="greetingEnglish" [(ngModel)]="form.greetingEnglish" maxlength="80" placeholder="e.g. Merry Christmas" /></label>
              <label>Greeting in Marathi (optional)<input name="greetingMarathi" lang="mr" [(ngModel)]="form.greetingMarathi" maxlength="80" /></label>
              <label>Short line in English (optional)<input name="lineEnglish" [(ngModel)]="form.lineEnglish" maxlength="120" /></label>
              <label>Short line in Marathi (optional)<input name="lineMarathi" lang="mr" [(ngModel)]="form.lineMarathi" maxlength="120" /></label>
            </div>
            <fieldset>
              <legend>Colours and movement</legend>
              <div class="grid">
                <label>Background<span class="colour"><input type="color" name="backgroundPick" [(ngModel)]="form.backgroundColor" aria-label="Pick the background colour" /><input name="backgroundColor" [(ngModel)]="form.backgroundColor" maxlength="7" /></span></label>
                <label>Text<span class="colour"><input type="color" name="textPick" [(ngModel)]="form.textColor" aria-label="Pick the text colour" /><input name="textColor" [(ngModel)]="form.textColor" maxlength="7" /></span></label>
                <label>Button and highlights<span class="colour"><input type="color" name="accentPick" [(ngModel)]="form.accentColor" aria-label="Pick the highlight colour" /><input name="accentColor" [(ngModel)]="form.accentColor" maxlength="7" /></span></label>
                <label>Drawing<select name="motif" [(ngModel)]="form.motif"><option [ngValue]="null">None</option><option *ngFor="let p of presets" [ngValue]="p.key">{{ p.name }}</option></select></label>
                <label>Falling over Home<select name="effect" [(ngModel)]="form.effect"><option *ngFor="let e of effects" [value]="e.key">{{ e.name }}</option></select></label>
              </div>
              <p class="warn" *ngIf="hardToRead() as ratio">The text colour is hard to read on this background (contrast {{ ratio }}, aim for 4.5 or more).</p>
            </fieldset>
            <label class="check"><input type="checkbox" name="showOnWelcome" [(ngModel)]="form.showOnWelcome" /> Show a welcome screen when the app opens during this festival (once a day)</label>
            <app-animation-field *ngIf="form.showOnWelcome" label="Welcome animation or picture (optional)" hint="Lottie (.json, .lottie), GIF, WebP, PNG, JPEG or MP4. Tall: 1080 × 1920. Leave the bottom quarter clear for the words and button." shape="9 / 16" [tall]="true" [(url)]="form.welcomeAnimationUrl" [(color)]="form.welcomeAnimationColor" [fallback]="form.backgroundColor"></app-animation-field>
            <app-animation-field label="Home header animation or picture (optional)" hint="Lottie (.json, .lottie), GIF, WebP, PNG, JPEG or MP4. 1400 × 704 (about 2:1). It replaces the banner picture and drawing." shape="700 / 352" [(url)]="form.headerAnimationUrl" [(color)]="form.headerAnimationColor" [fallback]="form.backgroundColor"></app-animation-field>
            <app-file-upload label="Banner picture (optional)" hint="700 × 352 px works best. JPEG, PNG or WebP up to 2 MB. It replaces the drawing." [previewUrl]="form.imageUrl ? img(form.imageUrl) : null" [busy]="busy()" (fileSelected)="takeImage($event)" (removed)="form.imageUrl = null"></app-file-upload>
            <p class="warn" *ngIf="problem() as missing">{{ missing }}</p>
          </form>
          <app-festival-preview [form]="form" [imageUrl]="form.imageUrl ? img(form.imageUrl) : null"></app-festival-preview>
        </div>
        <div panelActions class="buttons">
          <button type="button" class="ghost" (click)="close()">Cancel</button>
          <button type="button" [class.primary]="isPublished()" [class.ghost]="!isPublished()" [disabled]="busy() || !!problem()" (click)="save(false)">{{ isPublished() ? 'Save changes' : 'Save draft' }}</button>
          <button type="button" class="primary" *ngIf="!isPublished()" [disabled]="busy() || !!problem() || !!clash()" (click)="save(true)">Save and publish</button>
        </div>
      </app-side-panel>
    </section>
  `,
  styles: [`
    :host{display:flex;flex-direction:column;font-family:'Plus Jakarta Sans',sans-serif;color:var(--ink)}
    .check{display:flex;gap:8px;align-items:center}
    .check input{width:18px;height:18px}
    .page{flex:1;min-height:0;max-width:1280px;display:flex;flex-direction:column;gap:12px}
    .top{display:flex;justify-content:space-between;align-items:flex-end;gap:12px;flex-wrap:wrap}
    h2{font-family:'Bricolage Grotesque',sans-serif;font-size:28px;letter-spacing:-1px;margin:0 0 4px;color:var(--ink)}
    .muted{color:var(--muted);font-size:12px;margin:0}
    app-data-table small{display:block;font-size:11px;color:var(--muted);margin-top:2px}
    app-data-table small.warn{color:#8A4B00}
    .look{display:inline-flex;align-items:center;gap:8px;border-radius:10px;padding:6px 10px;font-weight:800}
    .look i{width:14px;height:14px;border-radius:50%}
    .with-preview{display:grid;grid-template-columns:minmax(0,1fr) 290px;gap:16px;align-items:start}
    .with-preview>app-festival-preview{position:sticky;top:0}
    @media(max-width:900px){.with-preview{grid-template-columns:1fr}.with-preview>app-festival-preview{position:static}}
    .card{background:var(--card-bg,#F5F5F7);border-radius:24px;padding:20px;display:grid;gap:12px;color:var(--on-card,#141118)}
    .grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(200px,1fr));gap:12px}
    label{display:grid;gap:4px;font-size:11px;font-weight:700;align-content:start}
    input,select{border:1px solid rgba(20,17,24,.2);border-radius:12px;padding:8px 10px;font:inherit;background:#fff;color:#141118;min-width:0}
    .colour{display:flex;gap:8px}
    .colour input[type=color]{width:46px;padding:3px;height:38px;cursor:pointer;flex:none}
    .colour input:not([type=color]){flex:1}
    fieldset{border:1px solid rgba(20,17,24,.2);border-radius:12px;padding:10px 14px;display:grid;gap:10px;min-width:0}
    legend{font-size:12px;font-weight:700;padding:0 6px}
    .design-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(120px,1fr));gap:8px}
    .design-tile{display:flex;align-items:center;gap:8px;border:2px solid rgba(20,17,24,.2);border-radius:12px;padding:8px 10px;background:#fff;color:#141118;font:700 12px 'Plus Jakarta Sans',sans-serif;cursor:pointer;min-height:44px}
    .design-tile.on{border-color:#141118;box-shadow:0 0 0 2px #FFD400}
    .swatch{width:18px;height:18px;border-radius:50%;flex:none;border:1px solid rgba(20,17,24,.25)}
    .hint{margin:0;font-size:11px;color:var(--muted)}
    .warn{margin:0;font-size:12px;font-weight:700;color:#8A4B00}
    .buttons{display:flex;gap:10px;flex-wrap:wrap;justify-content:flex-end}
    .primary{border:0;border-radius:999px;background:#FFD400;color:#141118;padding:10px 20px;font:800 12px 'Plus Jakarta Sans',sans-serif;cursor:pointer}
    .primary:disabled,.ghost:disabled,.act:disabled{opacity:.5;cursor:default}
    .ghost{border:1px solid rgba(20,17,24,.35);border-radius:999px;background:transparent;padding:10px 20px;font:800 12px 'Plus Jakarta Sans',sans-serif;cursor:pointer}
    .badge{justify-self:start;border-radius:999px;padding:3px 10px;font-size:10px;font-weight:800;background:#ECECF0;white-space:nowrap}
    .badge-published{background:#02F34C}.badge-draft{background:#FFD400}.badge-off{background:#FFC6E2}
    .actions{display:flex;gap:6px;flex-wrap:wrap}
    .act{border:0;border-radius:999px;padding:6px 12px;font:800 11px 'Plus Jakarta Sans',sans-serif;cursor:pointer;background:#EEEAFF;color:#141118}
    .error{color:#C42F1D;font-weight:700;margin:0}
    .notice{color:#0B7A3E;font-weight:700;margin:0}
  `],
})
export class FestivalsComponent implements OnInit {
  private api = inject(ApiService);
  private config = inject(ConfigService);

  readonly presets = PRESETS;
  readonly effects = EFFECTS;
  form: FestivalForm = emptyForm();

  readonly festivals = signal<Festival[]>([]);
  readonly columns: DataColumn[] = [{ key: 'festival', label: 'Festival' }, { key: 'dates', label: 'Dates' }, { key: 'look', label: 'Look' }, { key: 'status', label: 'Status' }, { key: 'action', label: 'Action' }];
  readonly page = signal(1);
  readonly pageSize = signal<number>(DEFAULT_PAGE_SIZE);
  readonly filters = filterState('festivals');
  private readonly found = computed(() => facets(this.festivals(), this.filters.selected(), { status: f => f.status, when: f => f.when }));
  readonly shown = computed(() => this.found().shown);
  readonly groups = computed<FilterGroup[]>(() => {
    const found = this.found(), all = this.festivals();
    const group = (key: string, label: string, of: (row: Festival) => string, name: (value: string) => string = v => v): FilterGroup =>
      ({ key, label, options: [...new Set(all.map(of))].sort().map(value => ({ value, label: name(value), count: found.count(key, value) })) });
    return [group('status', 'Status', f => f.status, v => this.statusName(v)), group('when', 'When', f => f.when)];
  });
  readonly shownPage = computed(() => Math.min(this.page(), pageCount(this.shown().length, this.pageSize())));
  readonly pageRows = computed(() => this.shown().slice((this.shownPage() - 1) * this.pageSize(), this.shownPage() * this.pageSize()));

  /** The new or edit form is open. */
  readonly open = signal(false);
  readonly editing = signal<Festival | null>(null);
  readonly loading = signal(false);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly notice = signal<string | null>(null);

  ngOnInit() { this.loading.set(true); this.load(); }

  onFilters(next: Selection) { this.filters.set(next); this.page.set(1); }
  clearFilters() { this.filters.clear(); this.page.set(1); }
  statusName(status: string) { return status === 'Off' ? 'Switched off' : status; }
  effectName(key: string) { return EFFECTS.find(e => e.key === key)?.name ?? key; }
  days(start: string, end: string) { const n = dayCount(start, end); return n === 0 ? '' : n === 1 ? '1 day' : `${n} days`; }
  img(url: string): string { return url.startsWith('/') ? this.config.getBaseUrl().replace(/\/api\/?$/, '') + url : url; }

  load() {
    this.api.get<Festival[]>('/admin/festivals').subscribe({
      next: r => { this.festivals.set(r.data ?? []); this.loading.set(false); },
      error: e => { this.error.set(e?.message ?? 'Could not load festivals.'); this.loading.set(false); },
    });
  }

  startNew() {
    this.form = emptyForm();
    this.editing.set(null);
    this.error.set(null); this.notice.set(null);
    this.open.set(true);
  }

  edit(festival: Festival) {
    const { id, status, when, warnings, ...fields } = festival;
    this.form = { ...fields };
    this.editing.set(festival);
    this.error.set(null); this.notice.set(null);
    this.open.set(true);
  }

  close() { this.open.set(false); this.editing.set(null); this.error.set(null); }

  isPublished() { return this.editing()?.status === 'Published'; }
  isPreset(key: string) { const p = PRESETS.find(x => x.key === key)!; return this.form.motif === key && this.form.backgroundColor.toUpperCase() === p.bg.toUpperCase(); }

  usePreset(key: string) {
    const p = PRESETS.find(x => x.key === key);
    if (!p) return;
    Object.assign(this.form, { motif: p.key, backgroundColor: p.bg.toUpperCase(), textColor: p.ink.toUpperCase(), accentColor: p.ctaBg.toUpperCase(), effect: p.effect });
    this.form.nameEnglish ||= p.name;
    this.form.nameMarathi ||= p.mr;
  }

  /** A start after the end moves the end with it. */
  setStart(value: string) {
    this.form.startDate = value;
    if (value && (!this.form.endDate || this.form.endDate < value)) this.form.endDate = value;
  }

  /** What still stops this form being saved, or null. */
  problem(): string | null {
    const f = this.form;
    if (!f.nameEnglish.trim() || !f.nameMarathi.trim()) return 'Give the name in English and Marathi.';
    if (!f.startDate || !f.endDate) return 'Choose the start and end dates.';
    if (f.endDate < f.startDate) return 'The end date cannot be before the start date.';
    if (dayCount(f.startDate, f.endDate) > MAX_DAYS) return `A festival can run for up to ${MAX_DAYS} days.`;
    if (![f.backgroundColor, f.textColor, f.accentColor].every(isColor)) return 'Colours are written like #B71C1C.';
    return null;
  }

  /** Another published festival that shares a day with the form's dates. */
  clash(): Festival | null {
    const f = this.form, own = this.editing()?.id;
    if (!f.startDate || !f.endDate) return null;
    return this.festivals().find(x => x.id !== own && x.status === 'Published' && x.startDate <= f.endDate && f.startDate <= x.endDate) ?? null;
  }

  /** The contrast to show when the text is hard to read, otherwise null. */
  hardToRead(): string | null {
    const { backgroundColor, textColor } = this.form;
    if (!isColor(backgroundColor) || !isColor(textColor)) return null;
    const ratio = contrast(backgroundColor, textColor);
    return ratio < 4.5 ? ratio.toFixed(1) : null;
  }

  takeImage(file: File) {
    if (this.busy()) return;
    const data = new FormData();
    data.append('file', file);
    this.busy.set(true); this.error.set(null);
    this.api.post<{ imageUrl: string }>('/admin/campaigns/image', data).subscribe({
      next: r => { this.busy.set(false); this.form.imageUrl = r.data?.imageUrl ?? null; },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not upload the picture.'); },
    });
  }

  /** Saves the form and, when asked, publishes it. If only publishing fails the saved draft stays open with the reason. */
  save(andPublish: boolean) {
    if (this.busy() || this.problem()) return;
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    const editing = this.editing();
    const body = { ...this.form };
    const call = editing ? this.api.put<Festival>('/admin/festivals/' + editing.id, body) : this.api.post<Festival>('/admin/festivals', body);
    call.subscribe({
      next: r => {
        const saved = r.data!;
        if (!andPublish) { this.done(`${saved.nameEnglish} saved.`); return; }
        this.editing.set(saved);
        this.api.post<Festival>(`/admin/festivals/${saved.id}/publish`).subscribe({
          next: () => this.done(`${saved.nameEnglish} published.`),
          error: e => { this.busy.set(false); this.error.set('Saved, but not published. ' + (e?.message ?? '')); this.load(); },
        });
      },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not save the festival.'); },
    });
  }

  publish(festival: Festival) { this.act(this.api.post(`/admin/festivals/${festival.id}/publish`), `${festival.nameEnglish} published.`); }
  switchOff(festival: Festival) { this.act(this.api.post(`/admin/festivals/${festival.id}/switch-off`), `${festival.nameEnglish} switched off.`); }

  /** Makes next year's draft and opens it, because the dates usually need correcting. */
  copy(festival: Festival) {
    if (this.busy()) return;
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    this.api.post<Festival>(`/admin/festivals/${festival.id}/copy`).subscribe({
      next: r => {
        this.busy.set(false); this.load();
        if (r.data) { this.edit(r.data); this.notice.set('Copied as a draft. Check the dates.'); }
      },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not copy the festival.'); },
    });
  }

  remove(festival: Festival) {
    if (!window.confirm(`Delete the draft ${festival.nameEnglish}? This cannot be undone.`)) return;
    this.act(this.api.delete(`/admin/festivals/${festival.id}`), `${festival.nameEnglish} deleted.`);
  }

  private act(call: ReturnType<ApiService['delete']>, message: string) {
    if (this.busy()) return;
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    call.subscribe({
      next: () => this.done(message),
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not change the festival.'); },
    });
  }

  private done(message: string) {
    this.busy.set(false); this.close(); this.notice.set(message); this.load();
  }
}
