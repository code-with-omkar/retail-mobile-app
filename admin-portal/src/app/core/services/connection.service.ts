import { Injectable, signal } from '@angular/core';

export const OFFLINE_MESSAGE = 'Cannot reach the server. Check your internet connection and try again.';
export const UNAVAILABLE_MESSAGE = 'The service is unavailable right now. Please try again.';
export const SERVER_MESSAGE = 'Something went wrong on our side. Please try again.';
export const MAINTENANCE_MESSAGE = 'We are doing some maintenance. Please try again shortly.';

/** Whether the server can be reached and whether it is in maintenance, for the banner over every page. */
@Injectable({ providedIn: 'root' })
export class ConnectionService {
  readonly offline = signal(typeof navigator !== 'undefined' && navigator.onLine === false);
  readonly maintenance = signal<string | null>(null);

  constructor() {
    if (typeof window === 'undefined') return;
    window.addEventListener('offline', () => this.offline.set(true));
    window.addEventListener('online', () => this.offline.set(false));
  }

  reached() {
    this.offline.set(false);
    this.maintenance.set(null);
  }
}
