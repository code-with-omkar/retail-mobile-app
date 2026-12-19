import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ApiService } from '../../core/services/api.service';
import { HomeLayoutComponent, HomeSection } from './home-layout.component';

const section = (key: string, over: Partial<HomeSection> = {}): HomeSection => ({ key, sortOrder: 0, isVisible: true, background: null, boxSize: 'medium', rows: 1, campaignId: null, campaignTitle: null, ...over });
const four = () => [section('BuyAgain'), section('TodaysDeals'), section('SpecialOffer', { isVisible: false }), section('OnlyForYou', { isVisible: false })];

describe('HomeLayoutComponent', () => {
  function open() {
    const api = {
      get: vi.fn((url: string) => of({ success: true, data: url === '/admin/campaigns' ? [{ id: 'o1', titleEn: 'Diwali', status: 'Sent' }, { id: 'o2', titleEn: 'Old', status: 'Cancelled' }] : four() })),
      put: vi.fn((_url: string, body: { sections: unknown[] }) => of({ success: true, data: body.sections.map(s => ({ ...(s as object), sortOrder: 0 })) })),
    };
    TestBed.configureTestingModule({ imports: [HomeLayoutComponent], providers: [{ provide: ApiService, useValue: api }] });
    const fixture = TestBed.createComponent(HomeLayoutComponent);
    fixture.detectChanges();
    return { api, component: fixture.componentInstance, text: () => fixture.nativeElement.textContent as string };
  }

  it('shows the four sections for the whole app, and only live offers to attach', () => {
    const { api, component, text } = open();

    expect(api.get).toHaveBeenCalledWith('/admin/home-sections');
    expect(text()).toContain('Special offer');
    expect(text()).toContain('Only for you');
    expect(text()).toContain('every customer in every store');
    expect(component.offers().map(o => o.id)).toEqual(['o1']);
  });

  it('moves a section and saves the order with the settings', () => {
    const { api, component } = open();
    component.sections.update(list => list.map(s => (s.key === 'SpecialOffer' ? { ...s, isVisible: true, background: '#6A1B9A', rows: 2, boxSize: 'large', campaignId: 'o1' } : s)));
    component.move(2, -1);

    component.save();

    const body = api.put.mock.calls[0][1] as { sections: { key: string; background: string; rows: number; campaignId: string }[] };
    expect(api.put.mock.calls[0][0]).toBe('/admin/home-sections');
    expect(body.sections.map(s => s.key)).toEqual(['BuyAgain', 'SpecialOffer', 'TodaysDeals', 'OnlyForYou']);
    expect(body.sections[1]).toMatchObject({ background: '#6A1B9A', rows: 2, campaignId: 'o1' });
    expect(component.notice()).toContain('Saved');
  });
});
