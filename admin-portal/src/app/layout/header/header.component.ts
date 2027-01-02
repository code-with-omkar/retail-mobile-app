import { Component, Input, Output, EventEmitter, computed, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { AuthService } from '../../core/services/auth.service';

/** The greeting for the time of day on this computer. */
export function greetingFor(time: Date): string {
  const hour = time.getHours();
  return hour < 12 ? 'Good morning' : hour < 17 ? 'Good afternoon' : 'Good evening';
}

@Component({
  selector: 'app-header',
  standalone: true,
  imports: [CommonModule],
  template: `
    <header class="topbar">
      <div class="header-left">
        <p class="eyebrow">{{ dateLabel }}</p>
        <h1>{{ greeting() }}, {{ userName() }} <span>✦</span></h1>
      </div>
      <div class="top-actions">
        <span class="api" *ngIf="showApi" role="status" [class.off]="!isOnline" [attr.title]="isOnline ? 'API connected' : 'API not reachable'" [attr.aria-label]="isOnline ? 'API connected' : 'API not reachable'">
          <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path [attr.d]="isOnline ? 'M5 12.5a10 10 0 0 1 14 0M8.5 16a5 5 0 0 1 7 0M2 9a15 15 0 0 1 20 0M12 20h.01' : 'M3 3l18 18M8.5 16a5 5 0 0 1 7 0M5 12.5a10 10 0 0 1 5-2.7M14 5.2A15 15 0 0 1 22 9M12 20h.01'"/></svg>
        </span>
        <button class="sound" type="button" *ngIf="showSound" [class.off]="!soundOn || soundBlocked" [attr.aria-pressed]="soundOn" (click)="onSound.emit()"
          [attr.title]="soundTitle()" [attr.aria-label]="soundTitle()">
          <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path [attr.d]="soundOn ? 'M11 5 6 9H3v6h3l5 4zM15 9a4 4 0 0 1 0 6M18 6a8 8 0 0 1 0 12' : 'M11 5 6 9H3v6h3l5 4zM16 9l6 6M22 9l-6 6'"/></svg>
        </button>
        <button class="logout-button" type="button" (click)="onLogout.emit()">
          Logout
        </button>
        <div class="mini-avatar" (click)="onUserMenu.emit()">
          {{ userInitials() }}
        </div>
      </div>
    </header>
  `,
  styles: [`
    .topbar {
      display: flex;
      justify-content: space-between;
      align-items: flex-start;
      margin-bottom: 18px;
    }

    .header-left { flex: 1; }

    .eyebrow {
      margin: 0 0 7px;
      color:var(--muted);
      font-size: 10px;
      font-weight: 700;
      letter-spacing: 1.5px;
      font-family: 'Plus Jakarta Sans', sans-serif;
      text-transform: uppercase;
    }

    h1 {
      margin: 0;
      font-size: 25px;
      letter-spacing: -0.8px;
      font-family: 'Bricolage Grotesque', sans-serif;
      font-weight: 800;
      color:var(--ink);
    }

    h1 span { color: var(--ink); font-size: 20px; }

    .top-actions { display: flex; align-items: center; gap: 11px; }

    .api { display: grid; place-items: center; width: 36px; height: 36px; border-radius: 50%; background: #D9F7E3; color: #15803D; }
    .api.off { background: #FFE0E6; color: #BE123C; }

    .sound { display: grid; place-items: center; width: 36px; height: 36px; flex-shrink: 0; border: 0; border-radius: 50%; background: #FFD400; color: #141118; cursor: pointer; padding: 0; }
    .sound.off { background: #ECEAF3; color: #5E5A66; }

    .icon-button {
      border: 0;
      background: #F5F5F7;
      color: #141118;
      cursor: pointer;
      width: 36px;
      height: 36px;
      border-radius: 50%;
      display: flex;
      align-items: center;
      justify-content: center;
      font-size: 15px;
      transition: background .2s;
    }

    .icon-button:hover { background: #FFF1A8; }

    .logout-button {
      border: 1px solid #D9D7DF;
      background: #fff;
      color: #141118;
      cursor: pointer;
      min-height: 36px;
      padding: 0 16px;
      border-radius: 999px;
      font-size: 11px;
      font-weight: 800;
      font-family: 'Plus Jakarta Sans', sans-serif;
      transition: background .2s;
    }

    .logout-button:hover { background: #FFF1A8; }

    .mini-avatar {
      display: grid;
      place-items: center;
      width: 36px;
      height: 36px;
      border-radius: 50%;
      background: #FFD400;
      color: #141118;
      font-weight: 800;
      font-size: 11px;
      cursor: pointer;
      transition: transform .2s;
      font-family: 'Plus Jakarta Sans', sans-serif;
    }

    .mini-avatar:hover { transform: scale(1.06); }

    @media (max-width: 1000px) {
      h1 { font-size: 20px; }
    }

    @media (max-width: 720px) {
      .topbar { gap: 15px; }
      h1 { font-size: 18px; }
      .icon-button { width: 32px; height: 32px; }
    }
  `],
})
export class HeaderComponent {
  private authService = inject(AuthService);

  @Input() dateLabel = '';
  /** The connection mark, for administrators only. */
  @Input() showApi = false;
  @Input() isOnline = true;
  /** The new order chime, for those who handle orders. */
  @Input() showSound = false;
  @Input() soundOn = true;
  @Input() soundBlocked = false;
  @Output() onSound = new EventEmitter<void>();

  soundTitle(): string {
    if (!this.soundOn) return 'New order sound is off. Press to switch it on.';
    return this.soundBlocked ? 'Click anywhere to allow the new order sound.' : 'New order sound is on. Press to switch it off.';
  }
  @Output() onSearch = new EventEmitter<void>();
  @Output() onNotifications = new EventEmitter<void>();
  @Output() onUserMenu = new EventEmitter<void>();
  @Output() onLogout = new EventEmitter<void>();

  greeting(): string { return greetingFor(new Date()); }

  readonly userName = computed(() => this.authService.userContext()?.displayName || 'User');
  readonly userInitials = computed(() => {
    const name = this.authService.userContext()?.displayName;
    return name ? name.split(' ').map((n: string) => n[0]).join('').toUpperCase().slice(0, 2) : 'AK';
  });
}
