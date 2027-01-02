import { CommonModule } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonComponent } from '../../shared/components/button/button.component';
import { Permission } from '../../core/models/domain.model';
import { RoleDefinition, UserMasterService } from '../../core/services/user-master.service';
import { Accent, accentFor, cycleAccent, initialsOf, permissionGroup } from '../../shared/utils/palette';
import { iconUrl } from '../../layout/shell/decorate';

const GROUP_ICONS: Record<string, string> = { customer: 'eye', delivery: 'truck', orders: 'bag', permissions: 'key', roles: 'shield', store: 'pin', users: 'mail' };
const groupIconOf = (name: string) => iconUrl(GROUP_ICONS[name.toLowerCase()] ?? 'box');
/** The same group always gets the same colour. */
const toneOf = (name: string) => Math.max(0, Object.keys(GROUP_ICONS).indexOf(name.toLowerCase())) % 6;


interface PermissionGroup {
  name: string;
  accent: Accent;
  items: Permission[];
  enabled: number;
}

@Component({
  selector: 'app-role-master',
  standalone: true,
  imports: [CommonModule, FormsModule, ButtonComponent],
  template: `
    <main class="page">
      <header class="heading">
        <h1>Roles</h1>
        <p>Choose a role, then switch on what it may do.</p>
      </header>

      <section class="workspace">
        <aside class="roles" aria-label="Roles">
          <button
            type="button"
            *ngFor="let role of roles(); let n = index"
            class="role-card"
            [attr.data-tone-n]="n % 6"
            [class.selected]="role.id === selectedRole()?.id"
            (click)="selectRole(role)"
          >
            <span class="badge">{{ initials(role.name) }}</span>
            <span class="meta">
              <strong>{{ role.name }}</strong>
              <small>{{ role.code }}</small>
            </span>
            <span class="count" [attr.title]="role.permissions.length + ' permissions'"><i [style.--ic]="icon('key')" aria-hidden="true"></i>{{ role.permissions.length }}</span>
          </button>
        </aside>

        <div class="detail" *ngIf="selectedRole() as role; else empty">
          <div class="band">
            <span class="chipicon big" aria-hidden="true"><i [style.--ic]="icon('shield')"></i></span>
            <div class="band-text">
              <h2>{{ role.name }}</h2>
              <p>{{ role.description || 'No description provided.' }}</p>
            </div>
            <div class="band-actions">
              <span class="dirty" *ngIf="isDirty()">Unsaved changes</span>
              <app-button label="Save permissions" (onClick)="save()" [disabled]="isSaving() || !isDirty()" [loading]="isSaving()" />
            </div>
          </div>

          <div class="summary">
            <div class="progress">
              <div class="progress-top"><strong>{{ selectedPermissionIds().length }} of {{ permissions().length }} permissions enabled</strong><span>{{ percent() }}%</span></div>
              <div class="track"><div class="fill" [style.width.%]="percent()"></div></div>
            </div>
            <div class="search">
              <span aria-hidden="true">⌕</span>
              <input type="text" placeholder="Filter permissions" [ngModel]="query()" (ngModelChange)="query.set($event)" />
            </div>
          </div>

          <div class="body">
            <section class="group" *ngFor="let group of groups(); trackBy: byName" [attr.data-tone-n]="tone(group.name)">
              <header>
                <span class="chipicon" aria-hidden="true"><i [style.--ic]="groupIcon(group.name)"></i></span>
                <h3>{{ group.name }}</h3>
                <span class="group-count" [class.full]="group.enabled === group.items.length">{{ group.enabled }}/{{ group.items.length }}</span>
                <span class="spacer"></span>
                <button type="button" class="all" (click)="setGroup(group, true)">Select all</button>
                <button type="button" class="none-of" (click)="setGroup(group, false)">Clear</button>
              </header>
              <label class="permission" *ngFor="let permission of group.items; trackBy: byId">
                <span class="info">
                  <strong>{{ permission.name }}</strong>
                  <small><code>{{ permission.code }}</code> · {{ permission.description }}</small>
                </span>
                <input type="checkbox" role="switch" [checked]="isSelected(permission.id)" (change)="toggle(permission.id)">
              </label>
            </section>

            <p class="none" *ngIf="!groups().length">No permissions match "{{ query() }}".</p>
            <p class="error" *ngIf="error()">{{ error() }}</p>
          </div>
        </div>
        <ng-template #empty><div class="empty">Select a role to manage its permissions.</div></ng-template>
      </section>
    </main>
  `,
  styles: [`
    :host { display: flex; flex-direction: column; flex: 1 1 0; min-height: 520px; color: var(--ink); font-family: 'Plus Jakarta Sans', sans-serif; }
    .page { flex: 1; min-height: 0; display: flex; flex-direction: column; gap: 14px; }
    h1 { margin: 0 0 4px; font: 800 28px 'Bricolage Grotesque', sans-serif; letter-spacing: -1px; color: var(--ink); }
    .heading p { margin: 0; color: var(--muted); font-size: 12px; }
    .workspace { flex: 1; min-height: 0; display: grid; grid-template-columns: 270px minmax(0, 1fr); grid-template-rows: minmax(0, 1fr); gap: 14px; }
    .roles { display: flex; flex-direction: column; gap: 10px; overflow-y: auto; }
    .role-card { display: flex; align-items: center; gap: 12px; width: 100%; text-align: left; border: 0; border-radius: 20px; padding: 12px 14px; cursor: pointer; background: #fff; color: #141118; font-family: inherit; flex-shrink: 0; }
    .role-card.selected { box-shadow: inset 5px 0 0 #FFD400; }
    .badge { display: grid; place-items: center; width: 40px; height: 40px; border-radius: 14px; background: var(--tint); color: var(--strong); font: 800 13px 'Bricolage Grotesque', sans-serif; flex-shrink: 0; }
    .meta { flex: 1; min-width: 0; display: grid; gap: 2px; }
    .meta strong { font-weight: 800; font-size: 13px; }
    small { color: #5E5A66; font-size: 11px; }
    .count { display: inline-flex; align-items: center; gap: 5px; background: var(--tint); color: var(--strong); border-radius: 999px; padding: 4px 10px; font-size: 11px; font-weight: 800; }
    .count i { width: 12px; height: 12px; }

    .detail { min-height: 0; display: flex; flex-direction: column; background: #fff; color: #141118; border-radius: 24px; overflow: hidden; }
    .band { display: flex; gap: 14px; align-items: center; padding: 18px 22px; border-bottom: 2px solid #E6E0FA; flex-wrap: wrap; }
    .band-text { flex: 1; min-width: 160px; }
    .detail .band h2 { margin: 0 0 3px; font: 800 22px 'Bricolage Grotesque', sans-serif; letter-spacing: -.6px; color: #141118 !important; }
    .band p { margin: 0; font-size: 12px; color: #5E5A66; }
    .band-actions { display: flex; align-items: center; gap: 12px; }
    .chipicon.big { width: 48px; height: 48px; border-radius: 16px; background: #FFE7D3; color: #C2410C; }
    .dirty { background: #FFF3D6; color: #92400E; border-radius: 999px; padding: 5px 11px; font-size: 10px; font-weight: 800; }
    .summary { display: flex; gap: 18px; align-items: center; flex-wrap: wrap; padding: 14px 22px; }
    .progress { flex: 1; min-width: 240px; display: grid; gap: 8px; }
    .progress-top { display: flex; justify-content: space-between; font-size: 12px; }
    .track { height: 10px; background: #ECEAF3; border-radius: 999px; overflow: hidden; }
    .fill { height: 100%; border-radius: 999px; background: #22A55A; transition: width .25s ease; }
    .search { display: flex; align-items: center; gap: 8px; border: 1.5px solid #D9D7DF; border-radius: 14px; padding: 0 14px; min-width: 220px; }
    .search input { flex: 1; min-width: 0; background: transparent; border: 0; color: #141118; padding: 9px 0; font: 12px 'Plus Jakarta Sans', sans-serif; outline: none; }
    .search:focus-within { box-shadow: 0 0 0 3px rgba(255,212,0,.3); }

    .body { flex: 1; min-height: 0; overflow-y: auto; padding: 4px 22px 22px; display: grid; grid-template-columns: repeat(auto-fill, minmax(340px, 1fr)); gap: 14px; align-content: start; }
    .group { display: grid; gap: 8px; align-content: start; background: var(--tint); border-radius: 20px; padding: 12px; }
    .group header { display: flex; align-items: center; gap: 10px; }
    .group header .chipicon { background: #fff; }
    .group h3 { margin: 0; font: 800 14px 'Bricolage Grotesque', sans-serif; text-transform: capitalize; color: var(--strong); }
    .group-count { background: #fff; border-radius: 999px; padding: 2px 9px; font-size: 11px; font-weight: 800; color: #5E5A66; }
    .group-count.full { background: #BDF0CF; color: #14532D; }
    .spacer { flex: 1; }
    .group header button { border: 0; color: #141118; border-radius: 999px; padding: 6px 12px; font: 800 10px 'Plus Jakarta Sans', sans-serif; cursor: pointer; }
    .group header button.all { background: #DCD2FF; }
    .group header button.none-of { background: #FFB366; }
    .permission { display: flex; align-items: center; justify-content: space-between; gap: 14px; padding: 11px 14px; border-radius: 14px; cursor: pointer; background: #fff; }
    .info { display: grid; gap: 3px; min-width: 0; }
    .info strong { font-size: 12px; font-weight: 800; }
    code { font: 600 11px ui-monospace, Consolas, monospace; }
    input[type=checkbox] { appearance: none; flex-shrink: 0; width: 42px; height: 24px; border-radius: 999px; background: #D9D7DF; position: relative; cursor: pointer; margin: 0; }
    input[type=checkbox]::after { content: ''; position: absolute; top: 3px; left: 3px; width: 18px; height: 18px; border-radius: 50%; background: #fff; transition: transform .2s; }
    input[type=checkbox]:checked::after { transform: translateX(18px); }
    input[type=checkbox]:focus-visible { outline: 3px solid #141118; outline-offset: 2px; }
    .none, .empty { color: #5E5A66; text-align: center; padding: 24px; margin: 0; }
    .empty { background: #fff; border-radius: 24px; padding: 48px; }
    .error { background: #FFE0E6; border-radius: 16px; padding: 10px 14px; font-size: 12px; font-weight: 700; margin: 0; }
    @media (max-width: 900px) {
      :host { flex: 0 0 auto; }
      .workspace { grid-template-columns: minmax(0, 1fr); grid-template-rows: auto; }
      .roles { flex-direction: row; overflow-x: auto; padding-bottom: 6px; }
      .role-card { min-width: 220px; }
      .body { grid-template-columns: minmax(0, 1fr); overflow: visible; }
    }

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
export class RoleMasterComponent implements OnInit {
  private readonly service = inject(UserMasterService);
  readonly roles = signal<RoleDefinition[]>([]);
  readonly permissions = signal<Permission[]>([]);
  readonly selectedRole = signal<RoleDefinition | null>(null);
  readonly selectedPermissionIds = signal<string[]>([]);
  readonly isSaving = signal(false);
  readonly error = signal<string | null>(null);
  readonly query = signal('');

  readonly percent = computed(() => {
    const total = this.permissions().length;
    return total ? Math.round((this.selectedPermissionIds().length / total) * 100) : 0;
  });

  readonly isDirty = computed(() => {
    const role = this.selectedRole();
    if (!role) return false;
    const saved = new Set(role.permissions.map(permission => permission.id));
    const current = this.selectedPermissionIds();
    return saved.size !== current.length || current.some(id => !saved.has(id));
  });

  readonly groups = computed<PermissionGroup[]>(() => {
    const needle = this.query().trim().toLowerCase();
    const selected = new Set(this.selectedPermissionIds());
    const byGroup = new Map<string, Permission[]>();
    for (const permission of this.permissions()) {
      if (needle && !`${permission.name} ${permission.code} ${permission.description}`.toLowerCase().includes(needle)) continue;
      const name = permissionGroup(permission.code);
      byGroup.set(name, [...(byGroup.get(name) ?? []), permission]);
    }
    return [...byGroup.entries()].map(([name, items]) => ({
      name,
      items,
      accent: accentFor(name),
      enabled: items.filter(item => selected.has(item.id)).length,
    }));
  });

  ngOnInit(): void {
    this.service.getRoles().subscribe({ next: response => { this.roles.set(response.data ?? []); this.selectRole(this.roles()[0]); }, error: error => this.error.set(error.message) });
    this.service.getPermissions().subscribe({ next: response => this.permissions.set(response.data ?? []), error: error => this.error.set(error.message) });
  }

  readonly icon = iconUrl;
  readonly groupIcon = groupIconOf;
  readonly tone = toneOf;
  readonly byName = (_: number, g: PermissionGroup) => g.name;
  readonly byId = (_: number, p: Permission) => p.id;
  accentOf(role: RoleDefinition): Accent { return cycleAccent(this.roles().findIndex(item => item.id === role.id)); }
  initials(name: string): string { return initialsOf(name); }

  selectRole(role: RoleDefinition | undefined): void {
    if (!role) return;
    this.selectedRole.set(role);
    this.selectedPermissionIds.set(role.permissions.map(permission => permission.id));
    this.error.set(null);
  }

  isSelected(permissionId: string): boolean { return this.selectedPermissionIds().includes(permissionId); }

  toggle(permissionId: string): void {
    const current = this.selectedPermissionIds();
    this.selectedPermissionIds.set(this.isSelected(permissionId) ? current.filter(id => id !== permissionId) : [...current, permissionId]);
  }

  setGroup(group: PermissionGroup, enabled: boolean): void {
    const ids = new Set(group.items.map(item => item.id));
    const rest = this.selectedPermissionIds().filter(id => !ids.has(id));
    this.selectedPermissionIds.set(enabled ? [...rest, ...ids] : rest);
  }

  save(): void {
    const role = this.selectedRole();
    if (!role) return;
    this.isSaving.set(true);
    this.service.updateRolePermissions(role.id, this.selectedPermissionIds()).subscribe({
      next: response => { if (response.data) { this.roles.update(roles => roles.map(item => item.id === role.id ? response.data! : item)); this.selectedRole.set(response.data); } this.isSaving.set(false); },
      error: error => { this.error.set(error.message); this.isSaving.set(false); },
    });
  }
}
