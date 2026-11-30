import { CommonModule } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Permission } from '../../core/models/domain.model';
import { UserMasterService } from '../../core/services/user-master.service';
import { Accent, accentFor, permissionGroup } from '../../shared/utils/palette';
import { iconUrl } from '../../layout/shell/decorate';

const GROUP_ICONS: Record<string, string> = { customer: 'eye', delivery: 'truck', orders: 'bag', permissions: 'key', roles: 'shield', store: 'pin', users: 'mail' };
const groupIconOf = (name: string) => iconUrl(GROUP_ICONS[name.toLowerCase()] ?? 'box');
/** The same group always gets the same colour. */
const toneOf = (name: string) => Math.max(0, Object.keys(GROUP_ICONS).indexOf(name.toLowerCase())) % 6;


interface GroupChip { name: string; count: number; accent: Accent; }

@Component({
  selector: 'app-permission-master',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <main class="page">
      <header class="heading">
        <h1>Permissions</h1>
        <p>What the roles of your organization can be allowed to do.</p>
      </header>

      <div class="stats">
        <article class="stat" data-tone-n="0"><span class="chipicon" aria-hidden="true"><i [style.--ic]="icon('key')"></i></span><div><p>Permissions</p><strong>{{ permissions().length }}</strong></div></article>
        <article class="stat" data-tone-n="3"><span class="chipicon" aria-hidden="true"><i [style.--ic]="icon('circleCheck')"></i></span><div><p>Active</p><strong>{{ activeCount() }}</strong></div></article>
        <article class="stat" data-tone-n="2"><span class="chipicon" aria-hidden="true"><i [style.--ic]="icon('pause')"></i></span><div><p>Inactive</p><strong>{{ permissions().length - activeCount() }}</strong></div></article>
        <article class="stat" data-tone-n="1"><span class="chipicon" aria-hidden="true"><i [style.--ic]="icon('box')"></i></span><div><p>Groups</p><strong>{{ chips().length }}</strong></div></article>
      </div>

      <div class="controls">
        <div class="search">
          <span aria-hidden="true">⌕</span>
          <input type="text" placeholder="Search by name, code or description" [ngModel]="query()" (ngModelChange)="query.set($event)" />
        </div>
        <div class="chips" role="tablist" aria-label="Filter by group">
          <button type="button" class="chip all" [class.active]="group() === 'all'" (click)="group.set('all')">All <b>{{ permissions().length }}</b></button>
          <button type="button" class="chip" *ngFor="let chip of chips()" [class.active]="group() === chip.name" (click)="group.set(chip.name)">
            {{ chip.name }} <b>{{ chip.count }}</b>
          </button>
        </div>
      </div>

      <section class="board">
        <div class="grid">
          <article class="card" *ngFor="let permission of filtered()" [attr.data-tone-n]="tone(groupOf(permission))">
            <header>
              <span class="chipicon" aria-hidden="true"><i [style.--ic]="groupIcon(groupOf(permission))"></i></span>
              <span class="group">{{ groupOf(permission) }}</span>
              <span class="state" [class.on]="permission.isActive" [class.off]="!permission.isActive"><i [style.--ic]="icon(permission.isActive ? 'circleCheck' : 'pause')" aria-hidden="true"></i>{{ permission.isActive ? 'Active' : 'Inactive' }}</span>
            </header>
            <div class="content">
              <h2>{{ permission.name }}</h2>
              <p>{{ permission.description }}</p>
              <code>{{ permission.code }}</code>
            </div>
          </article>
        </div>
        <p class="none" *ngIf="!filtered().length && !error()">No permissions match your filters.</p>
        <p class="error" *ngIf="error()">{{ error() }}</p>
      </section>
    </main>
  `,
  styles: [`
    :host { display: flex; flex-direction: column; flex: 1 0 auto; color: var(--ink); font-family: 'Plus Jakarta Sans', sans-serif; }
    .page { flex: 1; width: 100%; display: flex; flex-direction: column; gap: 14px; }
    h1 { margin: 0 0 4px; font: 800 28px 'Bricolage Grotesque', sans-serif; letter-spacing: -1px; color: var(--ink); }
    .heading p { margin: 0; color: var(--muted); font-size: 12px; }
    .stats { display: grid; grid-template-columns: repeat(4, 1fr); gap: 12px; }
    .stat { border-radius: 20px; padding: 14px 16px; display: flex; gap: 12px; align-items: center; background: var(--tint); color: #141118; }
    .stat .chipicon { background: var(--strong); color: #fff; }
    .stat p { margin: 0 0 2px; font-size: 11px; font-weight: 800; color: var(--strong); }
    .stat strong { font: 800 24px 'Bricolage Grotesque', sans-serif; letter-spacing: -.8px; }
    .controls { display: flex; gap: 12px; align-items: center; flex-wrap: wrap; }
    .search { display: flex; align-items: center; gap: 8px; background: #fff; border-radius: 999px; padding: 0 16px; color: #141118; width: 320px; max-width: 100%; }
    .search input { flex: 1; min-width: 0; background: transparent; border: 0; color: #141118; padding: 10px 0; font: 12px 'Plus Jakarta Sans', sans-serif; outline: none; }
    .search:focus-within { box-shadow: 0 0 0 3px rgba(255,212,0,.4); }
    .chips { display: flex; flex-wrap: wrap; gap: 8px; }
    .chip { border: 0; border-radius: 999px; padding: 8px 14px; font: 800 11px 'Plus Jakarta Sans', sans-serif; text-transform: capitalize; cursor: pointer; background: #fff; color: #141118; }
    .chip b { background: #ECEAF3; border-radius: 999px; padding: 0 7px; margin-left: 4px; font-size: 10px; }
    .chip.active { background: #FFD400; }
    .chip.active b { background: #fff; }
    .board { flex: 1; background: #fff; border-radius: 24px; padding: 16px; color: #141118; }
    .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(250px, 1fr)); gap: 12px; }
    .card { border-radius: 20px; background: var(--tint); padding: 14px; display: grid; gap: 12px; align-content: start; }
    .card header { display: flex; align-items: center; gap: 10px; }
    .card header .chipicon { background: #fff; }
    .group { flex: 1; font: 800 11px 'Plus Jakarta Sans', sans-serif; letter-spacing: 1px; text-transform: uppercase; color: var(--strong); }
    .state { display: inline-flex; align-items: center; gap: 5px; border-radius: 999px; padding: 4px 10px; font-size: 10px; font-weight: 800; background: #fff; }
    .state i { width: 12px; height: 12px; }
    .state.on { color: #15803D; } .state.off { color: #6F6A80; }
    .content { display: grid; gap: 6px; }
    .content h2 { margin: 0; font: 800 16px 'Bricolage Grotesque', sans-serif; letter-spacing: -.4px; color: #141118 !important; }
    .content p { margin: 0; color: #4B4755; font-size: 12px; line-height: 1.5; }
    code { justify-self: start; background: #fff; border-radius: 8px; padding: 2px 8px; font: 700 11px ui-monospace, Consolas, monospace; }
    .none { color: #5E5A66; text-align: center; padding: 28px; margin: 0; }
    .error { background: #FFE0E6; border-radius: 16px; padding: 10px 14px; font-size: 12px; font-weight: 700; margin: 0; }
    @media (max-width: 860px) { .stats { grid-template-columns: repeat(2, 1fr); } }
    @media (max-width: 520px) { .stats, .grid { grid-template-columns: 1fr; } }

    [data-tone-n="0"]{--tint:#E3EEFF;--strong:#1D4ED8}
    [data-tone-n="1"]{--tint:#EFE8FF;--strong:#6D28D9}
    [data-tone-n="2"]{--tint:#FFE7D3;--strong:#C2410C}
    [data-tone-n="3"]{--tint:#DDF6E6;--strong:#15803D}
    [data-tone-n="4"]{--tint:#DBF5FA;--strong:#0E7490}
    [data-tone-n="5"]{--tint:#FFF3D6;--strong:#B45309}
    i{display:inline-block;width:18px;height:18px;background:currentColor;-webkit-mask:var(--ic) center / contain no-repeat;mask:var(--ic) center / contain no-repeat;flex-shrink:0}
    .chipicon{display:grid;place-items:center;width:38px;height:38px;border-radius:13px;background:var(--tint,#EEEBFA);color:var(--strong,#4C3A99);flex-shrink:0}
  `],
})
export class PermissionMasterComponent implements OnInit {
  private readonly service = inject(UserMasterService);
  readonly permissions = signal<Permission[]>([]);
  readonly error = signal<string | null>(null);
  readonly query = signal('');
  readonly group = signal('all');

  readonly activeCount = computed(() => this.permissions().filter(permission => permission.isActive).length);

  readonly chips = computed<GroupChip[]>(() => {
    const counts = new Map<string, number>();
    for (const permission of this.permissions()) {
      const name = permissionGroup(permission.code);
      counts.set(name, (counts.get(name) ?? 0) + 1);
    }
    return [...counts.entries()].map(([name, count]) => ({ name, count, accent: accentFor(name) }));
  });

  readonly filtered = computed(() => {
    const needle = this.query().trim().toLowerCase();
    const group = this.group();
    return this.permissions().filter(permission =>
      (group === 'all' || permissionGroup(permission.code) === group) &&
      (!needle || `${permission.name} ${permission.code} ${permission.description}`.toLowerCase().includes(needle)));
  });

  ngOnInit(): void {
    this.service.getPermissions().subscribe({ next: response => this.permissions.set(response.data ?? []), error: error => this.error.set(error.message) });
  }

  readonly icon = iconUrl;
  readonly groupIcon = groupIconOf;
  readonly tone = toneOf;
  groupOf(permission: Permission): string { return permissionGroup(permission.code); }
  accentOf(permission: Permission): Accent { return accentFor(permissionGroup(permission.code)); }
}
