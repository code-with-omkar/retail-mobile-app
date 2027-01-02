import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ApiService } from '../../core/services/api.service';
import { LoaderComponent } from '../../shared/components/loader/loader.component';
import { PaginationComponent } from '../../shared/components/pagination/pagination.component';

export interface Suggestion { id: string; text: string; createdAt: string; customerName: string; customerPhone: string | null; }

/** What customers suggest for making the app better, newest first. They write it in the app under Profile. */
@Component({
  selector: 'app-suggestions',
  standalone: true,
  imports: [CommonModule, LoaderComponent, PaginationComponent],
  template: `
    <section class="page">
      <header>
        <h2>Suggestions</h2>
        <p class="muted">Customers send ideas from Profile → Suggest an improvement in the app.</p>
      </header>
      <p *ngIf="error()" class="error" role="alert">{{ error() }}</p>
      <app-loader *ngIf="loading()" message="Loading…"></app-loader>
      <p class="muted" *ngIf="!loading() && !error() && !items().length">No suggestions yet.</p>
      <article class="card" *ngFor="let s of items()">
        <p>{{ s.text }}</p>
        <small>{{ s.customerName }}<ng-container *ngIf="s.customerPhone"> · {{ s.customerPhone }}</ng-container> · {{ s.createdAt | date: 'd MMM y, h:mm a' }}</small>
      </article>
      <app-pagination *ngIf="total()" [page]="page()" [pageSize]="pageSize()" [total]="total()" (pageChange)="load($event)" (pageSizeChange)="resize($event)"></app-pagination>
    </section>
  `,
  styles: [`
    .page{display:flex;flex-direction:column;gap:12px}
    .card{background:var(--card,#fff);border:1px solid var(--border,#ececf0);border-radius:16px;padding:14px 16px;max-width:820px}
    .card p{margin:0 0 6px;white-space:pre-wrap;overflow-wrap:anywhere}
    .card small{color:var(--muted,#62606e)}
  `],
})
export class SuggestionsComponent implements OnInit {
  private readonly api = inject(ApiService);
  readonly items = signal<Suggestion[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = signal(25);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  ngOnInit() { this.load(1); }

  resize(size: number) { this.pageSize.set(size); this.load(1); }

  load(page: number) {
    this.page.set(page);
    this.loading.set(true);
    this.api.get<{ items: Suggestion[]; totalCount: number }>('/admin/suggestions', { params: { page, pageSize: this.pageSize() } }).subscribe({
      next: r => { this.items.set(r.data?.items ?? []); this.total.set(r.data?.totalCount ?? 0); this.error.set(null); this.loading.set(false); },
      error: e => { this.error.set(e?.message ?? 'Could not load the suggestions.'); this.loading.set(false); },
    });
  }
}
