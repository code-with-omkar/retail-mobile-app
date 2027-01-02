import { CommonModule } from '@angular/common';
import { Component, EventEmitter, Input, OnChanges, Output, SimpleChanges, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Observable, catchError, concatMap, from, map, of, switchMap, toArray } from 'rxjs';
import { Role, StaffCategory, Store, User } from '../../core/models/domain.model';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { SidePanelComponent } from '../../shared/components/side-panel/side-panel.component';

export interface DeliveryTimes { enabled: boolean; open: string; close: string; windowMinutes: number; capacity: number; cutoffMinutes: number; daysAhead: number; asapAllowed: boolean; }
interface DeliveryRules { default: DeliveryTimes; stores: { storeId: string; override: DeliveryTimes | null }[]; }
interface Commission { defaultPercent: number; stores: { storeId: string; overridePercent: number | null }[]; }

/** A person to add to the store with it. A row left empty is ignored. */
export interface NewMember { firstName: string; lastName: string; email: string; category: StaffCategory; }
export interface MadePassword { name: string; email: string; password: string; }

export const STEPS = ['Store details', 'Orders and delivery', 'Commission', 'Team (optional)'];

const blankStore = () => ({ name: '', address: '', latitude: null as number | null, longitude: null as number | null, serviceRadiusKm: 6, code: '', phoneNumber: '', isActive: true });
const blankTimes = (): DeliveryTimes => ({ enabled: false, open: '09:00', close: '21:00', windowMinutes: 60, capacity: 10, cutoffMinutes: 60, daysAhead: 2, asapAllowed: true });
const blankMember = (category = StaffCategory.StoreManager): NewMember => ({ firstName: '', lastName: '', email: '', category });
const started = (m: NewMember) => !!(m.firstName.trim() || m.lastName.trim() || m.email.trim());

/**
 * Everything about one store in one place: its details, when it takes orders and delivers, the commission, and the people who work there.
 * The store is saved first; delivery times, commission and team members follow, and anything that fails is said without losing the rest.
 */
@Component({
  selector: 'app-store-setup',
  standalone: true,
  imports: [CommonModule, FormsModule, SidePanelComponent],
  template: `
    <app-side-panel [wide]="true" [open]="open" [title]="saved() ? 'Edit ' + saved()!.name : 'New store'" (closed)="close()">
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>

      <section class="result" *ngIf="finished()">
        <p class="notice" role="status">The store is saved.</p>
        <p class="error" role="alert" *ngFor="let p of problems()">{{ p }}</p>
        <ng-container *ngIf="passwords().length">
          <p><strong>Temporary passwords.</strong> Give each person theirs now: it is shown only this once, and they choose their own at first sign-in.</p>
          <div class="pw" *ngFor="let p of passwords()"><span><strong>{{ p.name }}</strong><small>{{ p.email }}</small></span><code>{{ p.password }}</code></div>
        </ng-container>
      </section>

      <ng-container *ngIf="!finished()">
        <nav class="steps" aria-label="Store setup steps">
          <button type="button" *ngFor="let s of steps; let i = index" [class.on]="step() === i" [attr.aria-current]="step() === i ? 'step' : null" (click)="go(i)"><b>{{ i + 1 }}</b>{{ s }}</button>
        </nav>

        <section *ngIf="step() === 0" class="grid">
          <label class="wide">Store name<input name="storeName" maxlength="160" [(ngModel)]="form.name" /></label>
          <label class="wide">Address<textarea name="storeAddress" rows="3" maxlength="500" [(ngModel)]="form.address"></textarea></label>
          <label>Latitude<input type="number" step="0.000001" name="storeLat" [(ngModel)]="form.latitude" placeholder="19.0420" /></label>
          <label>Longitude<input type="number" step="0.000001" name="storeLon" [(ngModel)]="form.longitude" placeholder="73.0700" /></label>
          <p class="tip wide">In a maps app, press and hold on the store to copy its latitude and longitude.
            <a *ngIf="form.latitude !== null && form.longitude !== null" [href]="mapLink()" target="_blank" rel="noopener noreferrer">Check on the map</a></p>
          <label>Phone (optional)<input name="storePhone" maxlength="20" [(ngModel)]="form.phoneNumber" /></label>
        </section>

        <section *ngIf="step() === 1" class="grid">
          <label>Order number code<input name="storeCode" maxlength="8" [(ngModel)]="form.code" placeholder="KHG" /><small>Order numbers of this store start with it.</small></label>
          <label>Delivery radius (km)<input type="number" min="0.5" max="50" step="0.5" name="storeRadius" [(ngModel)]="form.serviceRadiusKm" /></label>
          <label class="check wide"><input type="checkbox" name="storeActive" [(ngModel)]="form.isActive" /> Open for orders</label>
          <h4 class="wide">Delivery times</h4>
          <label class="check wide"><input type="checkbox" name="defaultTimes" [(ngModel)]="defaultTimes" /> Use the default delivery times</label>
          <ng-container *ngIf="!defaultTimes">
            <label class="check wide"><input type="checkbox" name="enabled" [(ngModel)]="times.enabled" /> Customers can choose a delivery time</label>
            <label>Opens<input type="time" name="open" [(ngModel)]="times.open" step="300" /></label>
            <label>Closes<input type="time" name="close" [(ngModel)]="times.close" step="300" /></label>
            <label>Window length<select name="window" [(ngModel)]="times.windowMinutes"><option *ngFor="let m of windows" [ngValue]="m">{{ m }} minutes</option></select></label>
            <label>Orders per window<input type="number" name="capacity" [(ngModel)]="times.capacity" min="1" max="500" step="1" /></label>
            <label>Cut-off (minutes before a window starts)<input type="number" name="cutoff" [(ngModel)]="times.cutoffMinutes" min="0" max="1440" step="5" /></label>
            <label>Days to choose from (today included)<input type="number" name="days" [(ngModel)]="times.daysAhead" min="1" max="7" step="1" /></label>
            <label class="check wide"><input type="checkbox" name="asap" [(ngModel)]="times.asapAllowed" /> Also offer "as soon as possible"</label>
          </ng-container>
        </section>

        <section *ngIf="step() === 2" class="grid">
          <p class="tip wide">The share the platform takes from this store's product sales. The default is {{ defaultPercent() === null ? '…' : defaultPercent() + '%' }}.</p>
          <label class="check wide"><input type="checkbox" name="ownPercent" [(ngModel)]="ownPercent" /> This store has its own rate</label>
          <label *ngIf="ownPercent">Commission (%)<input type="number" name="percent" [(ngModel)]="percent" min="0" max="100" step="0.5" /></label>
        </section>

        <section *ngIf="step() === 3">
          <div class="members" *ngIf="team().length">
            <h4>Already in this store</h4>
            <p *ngFor="let u of team()"><strong>{{ u.fullName || (u.firstName + ' ' + u.lastName) }}</strong> <small>{{ u.email }} · {{ u.staffCategory === 'StoreManager' ? 'Store manager' : 'Store employee' }}</small></p>
          </div>
          <h4>Add people (you can skip this)</h4>
          <div class="member" *ngFor="let m of members; let i = index">
            <label>First name<input [name]="'first' + i" [(ngModel)]="m.firstName" maxlength="60" /></label>
            <label>Last name<input [name]="'last' + i" [(ngModel)]="m.lastName" maxlength="60" /></label>
            <label>Email (their sign-in)<input type="email" [name]="'email' + i" [(ngModel)]="m.email" maxlength="160" /></label>
            <label>Works as<select [name]="'category' + i" [(ngModel)]="m.category"><option value="StoreManager">Store manager</option><option value="StoreEmployee">Store employee</option></select></label>
            <button type="button" class="act ghost" *ngIf="members.length > 1" (click)="removeMember(i)">Remove</button>
          </div>
          <button type="button" class="act" (click)="addMember()">＋ Another person</button>
        </section>
      </ng-container>

      <div panelActions class="actions">
        <ng-container *ngIf="!finished(); else done">
          <button type="button" class="act ghost" (click)="close()">Cancel</button>
          <button type="button" class="act ghost" *ngIf="step() > 0" (click)="go(step() - 1)">Back</button>
          <button type="button" class="act" *ngIf="step() < steps.length - 1" (click)="next()">Next</button>
          <button type="button" class="primary" *ngIf="saved() || step() === steps.length - 1" [disabled]="busy()" (click)="save()">{{ busy() ? 'Saving…' : 'Save store' }}</button>
        </ng-container>
        <ng-template #done><button type="button" class="primary" (click)="close()">Done</button></ng-template>
      </div>
    </app-side-panel>
  `,
  styles: [`
    .steps{display:flex;gap:8px;flex-wrap:wrap}
    .steps button{display:flex;gap:8px;align-items:center;border:1px solid #D9D7DF;background:#fff;border-radius:999px;padding:7px 13px;font:800 11px 'Plus Jakarta Sans',sans-serif;color:var(--muted);cursor:pointer}
    .steps b{width:18px;height:18px;border-radius:50%;background:var(--line);display:grid;place-items:center;font-size:10px}
    .steps button.on{border-color:var(--ink);color:var(--ink)}
    .steps button.on b{background:var(--yellow)}
    section{display:grid;gap:12px;align-content:start}
    .grid{grid-template-columns:repeat(2,minmax(0,1fr))}
    .wide{grid-column:1/-1}
    h4{margin:6px 0 0;font-size:13px}
    label{display:grid;gap:4px;font-size:11px;font-weight:700;align-content:start}
    input:not([type=checkbox]),select,textarea{width:100%;box-sizing:border-box;border:1.5px solid #D9D7DF;border-radius:12px;padding:8px 10px;font:inherit;font-size:13px;background:#fff;color:var(--ink)}
    label.check{display:flex;gap:10px;align-items:center;font-size:13px}
    input[type=checkbox]{width:18px;height:18px;margin:0;flex:none}
    small,.tip{margin:0;font-size:12px;color:var(--muted);font-weight:500}
    .member{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px;border:1px solid var(--line);border-radius:14px;padding:12px}
    .member button{justify-self:start}
    .members p{margin:4px 0;font-size:13px}
    .pw{display:flex;justify-content:space-between;gap:12px;align-items:center;border:1px solid var(--line);border-radius:12px;padding:10px 12px}
    .pw span{display:grid}
    code{font-size:15px;font-weight:800;user-select:all;background:var(--card);border-radius:8px;padding:4px 10px}
    .actions{display:flex;gap:10px;flex-wrap:wrap;justify-content:flex-end}
    .primary,.act{border-radius:999px;font:800 11px 'Plus Jakarta Sans',sans-serif;cursor:pointer;color:var(--ink)}
    .primary{border:1px solid var(--yellow);background:var(--yellow);padding:10px 18px}
    .act{border:1px solid #D5CEF5;background:var(--soft);padding:8px 14px;justify-self:start}
    .act.ghost{background:#fff;border-color:#D9D7DF}
    .primary:disabled{opacity:.5;cursor:default}
    .error{color:var(--danger);font-weight:700;font-size:12px;margin:0}
    .notice{color:var(--success);font-weight:700;font-size:13px;margin:0}
    @media(max-width:640px){.grid,.member{grid-template-columns:1fr}}
  `],
})
export class StoreSetupComponent implements OnChanges {
  @Input() open = false;
  @Input() store: Store | null = null;
  @Output() closed = new EventEmitter<void>();
  /** The list should be read again; the text says what happened. */
  @Output() changed = new EventEmitter<string>();

  private api = inject(ApiService);
  private auth = inject(AuthService, { optional: true });

  readonly steps = STEPS;
  readonly windows = [30, 45, 60, 90, 120, 180];
  readonly step = signal(0);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly saved = signal<Store | null>(null);
  readonly finished = signal(false);
  readonly problems = signal<string[]>([]);
  readonly passwords = signal<MadePassword[]>([]);
  readonly team = signal<User[]>([]);
  readonly defaultPercent = signal<number | null>(null);

  form = blankStore();
  defaultTimes = true;
  times = blankTimes();
  ownPercent = false;
  percent: number | string = '';
  members: NewMember[] = [blankMember()];
  /** What the server holds now, so only real changes are sent. */
  private hadTimes = false;
  private hadPercent: number | null = null;

  ngOnChanges(changes: SimpleChanges) {
    if ((changes['open'] || changes['store']) && this.open) this.start(this.store);
  }

  start(store: Store | null) {
    this.saved.set(store);
    this.form = store ? { name: store.name, address: store.address, latitude: store.latitude, longitude: store.longitude, serviceRadiusKm: store.serviceRadiusKm, code: store.code ?? '', phoneNumber: store.phoneNumber ?? '', isActive: store.isActive } : blankStore();
    this.step.set(0); this.busy.set(false); this.error.set(null); this.finished.set(false); this.problems.set([]); this.passwords.set([]); this.team.set([]);
    this.defaultTimes = true; this.times = blankTimes(); this.ownPercent = false; this.percent = ''; this.members = [blankMember()];
    this.hadTimes = false; this.hadPercent = null;

    this.api.get<DeliveryRules>('/admin/delivery-slots').subscribe({
      next: r => {
        const own = r.data?.stores?.find(s => s.storeId === store?.id)?.override ?? null;
        this.hadTimes = !!own; this.defaultTimes = !own;
        if (r.data?.default) this.times = { ...(own ?? r.data.default) };
      },
      error: () => {},
    });
    this.api.get<Commission>('/admin/commission').subscribe({
      next: r => {
        this.defaultPercent.set(r.data?.defaultPercent ?? null);
        const own = r.data?.stores?.find(s => s.storeId === store?.id)?.overridePercent ?? null;
        this.hadPercent = own; this.ownPercent = own !== null; this.percent = own ?? r.data?.defaultPercent ?? '';
      },
      error: () => {},
    });
    if (store) {
      this.api.get<User[]>('/users').subscribe({
        next: r => this.team.set((r.data ?? []).filter(u => u.role === Role.StoreStaff && (u.storeId === store.id || !!u.storeIds?.includes(store.id)))),
        error: () => {},
      });
    }
  }

  mapLink() { return `https://www.google.com/maps/search/?api=1&query=${this.form.latitude},${this.form.longitude}`; }

  addMember() { this.members = [...this.members, blankMember(StaffCategory.StoreEmployee)]; }
  removeMember(i: number) { this.members = this.members.filter((_, at) => at !== i); }

  go(i: number) { this.error.set(null); this.step.set(i); }

  next() {
    const problem = this.problemIn(this.step());
    if (problem) this.error.set(problem); else this.go(this.step() + 1);
  }

  /** What is wrong with a step, or null. */
  problemIn(step: number): string | null {
    const f = this.form;
    if (step === 0 && (!f.name.trim() || !f.address.trim() || f.latitude === null || f.longitude === null)) return 'Fill in the name, address, latitude and longitude.';
    if (step === 1 && !f.code.trim()) return 'Give the order number code.';
    if (step === 2 && this.ownPercent) {
      const p = Number(this.percent);
      if (this.percent === '' || Number.isNaN(p) || p < 0 || p > 100) return 'Give a commission from 0 to 100.';
    }
    if (step === 3 && this.members.filter(started).some(m => !m.firstName.trim() || !m.lastName.trim() || !/^\S+@\S+\.\S+$/.test(m.email.trim()))) return 'For each person give a first name, last name and a valid email, or clear the row.';
    return null;
  }

  close() {
    this.closed.emit();
  }

  save() {
    if (this.busy()) return;
    for (let i = 0; i < this.steps.length; i++) {
      const problem = this.problemIn(i);
      if (problem) { this.step.set(i); this.error.set(problem); return; }
    }

    const f = this.form;
    const body = { name: f.name.trim(), address: f.address.trim(), latitude: Number(f.latitude), longitude: Number(f.longitude), serviceRadiusKm: Number(f.serviceRadiusKm), code: f.code.trim().toUpperCase(), phoneNumber: f.phoneNumber.trim() || null, isActive: f.isActive };
    const editing = this.saved();
    this.busy.set(true); this.error.set(null); this.problems.set([]);
    const call = editing ? this.api.put<Store>('/admin/stores/' + editing.id, body) : this.api.post<Store>('/admin/stores', body);
    call.pipe(
      switchMap(r => {
        const store = { ...(editing ?? {}), ...body, ...(r.data ?? {}) } as Store;
        this.saved.set(store);
        return from(this.extras(store)).pipe(concatMap(task => task), toArray());
      }),
    ).subscribe({
      next: () => {
        this.busy.set(false);
        this.changed.emit(editing ? 'Store saved.' : 'Store added. Set its stock on the Stock screen.');
        // Passwords and anything that failed stay on screen until the person has read them.
        if (this.problems().length || this.passwords().length) this.finished.set(true); else this.close();
      },
      error: e => { this.busy.set(false); this.error.set(e?.details?.message ?? e?.message ?? 'Could not save the store.'); },
    });
  }

  /** What follows saving the store. Each part reports its own failure and lets the others go on. */
  private extras(store: Store): Observable<unknown>[] {
    const tasks: Observable<unknown>[] = [];
    const guard = (what: string, call: Observable<unknown>) => call.pipe(catchError(e => {
      this.problems.set([...this.problems(), what + (e?.message ? ': ' + e.message : '.')]);
      return of(null);
    }));
    const t = this.times;
    if (!this.defaultTimes) {
      tasks.push(guard('The delivery times were not saved', this.api.put('/admin/delivery-slots/stores/' + store.id, { ...t, windowMinutes: Number(t.windowMinutes), capacity: Number(t.capacity), cutoffMinutes: Number(t.cutoffMinutes), daysAhead: Number(t.daysAhead) })));
    } else if (this.hadTimes) {
      tasks.push(guard('The delivery times were not saved', this.api.delete('/admin/delivery-slots/stores/' + store.id)));
    }
    const percent = this.ownPercent ? Number(this.percent) : null;
    if (percent !== this.hadPercent) tasks.push(guard('The commission was not saved', this.api.put('/admin/commission/stores/' + store.id, { percent })));

    for (const m of this.members.filter(started)) {
      const name = `${m.firstName.trim()} ${m.lastName.trim()}`, email = m.email.trim();
      const create = this.api.post<{ id: string }>('/users', {
        firstName: m.firstName.trim(), lastName: m.lastName.trim(), email, organizationId: this.auth?.userContext?.()?.organizationId,
        storeId: store.id, storeIds: [store.id], role: Role.StoreStaff, staffCategory: m.category, isActive: true,
      }).pipe(
        switchMap(r => {
          // Added: the row is not sent again if something else is retried.
          this.members = this.members.filter(row => row !== m);
          return this.api.post<{ temporaryPassword: string }>('/users/' + r.data!.id + '/temporary-password').pipe(
            map(p => this.passwords.set([...this.passwords(), { name, email, password: p.data!.temporaryPassword }])),
          );
        }),
      );
      tasks.push(guard(`${name} (${email}) was not fully added; check that the email is not already used`, create));
    }
    return tasks;
  }
}
