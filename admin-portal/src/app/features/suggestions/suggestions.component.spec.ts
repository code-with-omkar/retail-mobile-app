import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ApiService } from '../../core/services/api.service';
import { SuggestionsComponent } from './suggestions.component';

describe('SuggestionsComponent', () => {
  function open(items: unknown[]) {
    const api = { get: vi.fn(() => of({ success: true, data: { items, totalCount: items.length } })) };
    TestBed.configureTestingModule({ imports: [SuggestionsComponent], providers: [{ provide: ApiService, useValue: api }] });
    const fixture = TestBed.createComponent(SuggestionsComponent);
    fixture.detectChanges();
    return { api, text: fixture.nativeElement.textContent as string };
  }

  it('shows each suggestion with who sent it', () => {
    const { api, text } = open([{ id: 's1', text: 'Add dark mode', createdAt: '2026-12-15T10:00:00Z', customerName: 'Asha', customerPhone: '900000' }]);

    expect(api.get).toHaveBeenCalledWith('/admin/suggestions', { params: { page: 1, pageSize: 25 } });
    expect(text).toContain('Add dark mode');
    expect(text).toContain('Asha · 900000');
  });

  it('says so when there are none', () => {
    expect(open([]).text).toContain('No suggestions yet.');
  });
});
