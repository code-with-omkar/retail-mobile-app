import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ConnectionService } from './app/core/services/connection.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet],
  template: `
    @if (connection.maintenance(); as message) {
      <div class="service-bar" role="alert"><strong>We will be back soon.</strong> {{ message }}</div>
    } @else if (connection.offline()) {
      <div class="service-bar" role="alert"><strong>No connection.</strong> Changes cannot be saved until the server can be reached.</div>
    }
    <router-outlet></router-outlet>
  `,
  styles: ['.service-bar{position:sticky;top:0;z-index:1000;background:#141118;color:#fff;padding:9px 16px;text-align:center;font-size:13px}.service-bar strong{color:#FFD400;margin-right:6px}'],
})
export class AppComponent {
  readonly connection = inject(ConnectionService);
}
