import { TestBed } from '@angular/core/testing';
import { Observable, of, throwError } from 'rxjs';
import { ApiService } from '../../core/services/api.service';
import { FestivalsComponent } from './festivals.component';
import { PRESETS, contrast, dayCount, readableOn } from './festival.model';

const festival = (over: Record<string, unknown> = {}) => ({
  id: 'f1', nameEnglish: 'Christmas', nameMarathi: 'ख्रिसमस', greetingEnglish: 'Merry Christmas', greetingMarathi: null, lineEnglish: null, lineMarathi: null,
  startDate: '2026-12-20', endDate: '2026-12-31', backgroundColor: '#B71C1C', textColor: '#FFFFFF', accentColor: '#FFD400', motif: 'christmas', effect: 'confetti',
  imageUrl: null, status: 'Published', when: 'Upcoming', warnings: [], ...over,
});
const draft = festival({ id: 'f2', nameEnglish: 'Holi', status: 'Draft', startDate: '2027-03-20', endDate: '2027-03-23' });

type Call = (...a: any[]) => Observable<any>;

function open(opts: { list?: unknown; post?: Call; put?: Call; delete?: Call } = {}) {
  const api = {
    get: vi.fn((() => (opts.list instanceof Error ? throwError(() => ({ message: 'Offline' })) : of({ success: true, data: opts.list ?? [festival(), draft] }))) as Call),
    post: vi.fn(opts.post ?? (() => of({ success: true, data: festival({ id: 'new', status: 'Draft' }) }))),
    put: vi.fn(opts.put ?? (() => of({ success: true, data: draft }))),
    delete: vi.fn(opts.delete ?? (() => of({ success: true, data: true }))),
  };
  TestBed.configureTestingModule({ providers: [{ provide: ApiService, useValue: api }] });
  const fixture = TestBed.createComponent(FestivalsComponent);
  fixture.detectChanges();
  fixture.detectChanges();
  return { f: fixture, c: fixture.componentInstance, api };
}

const text = (f: { nativeElement: unknown }) => (f.nativeElement as HTMLElement).textContent ?? '';
const buttons = (f: { nativeElement: unknown }, label: string) => Array.from((f.nativeElement as HTMLElement).querySelectorAll('button')).filter(b => b.textContent?.trim() === label);

describe('festival helpers', () => {
  it('works out contrast, a readable text colour and the number of days', () => {
    expect(contrast('#000000', '#FFFFFF')).toBeCloseTo(21, 1);
    expect(readableOn('#FFD400')).toBe('#141118');
    expect(readableOn('#4A0E2E')).toBe('#FFFFFF');
    expect(dayCount('2026-12-20', '2026-12-31')).toBe(12);
    expect(dayCount('2026-12-31', '2026-12-30')).toBe(0);
    expect(dayCount('', '2026-12-30')).toBe(0);
  });

  it('offers the eight festival looks, all readable', () => {
    expect(PRESETS).toHaveLength(8);
    for (const p of PRESETS) expect(contrast(p.bg, p.ink)).toBeGreaterThanOrEqual(4.5);
  });
});

describe('FestivalsComponent', () => {
  it('lists festivals with their dates, status and the actions that fit it', () => {
    const { f } = open();

    expect(text(f)).toContain('Christmas');
    expect(text(f)).toContain('20 Dec 2026');
    expect(text(f)).toContain('12 days');
    expect(buttons(f, 'Publish')).toHaveLength(1);
    expect(buttons(f, 'Switch off')).toHaveLength(1);
    expect(buttons(f, 'Delete')).toHaveLength(1);
    expect(buttons(f, 'Copy to next year')).toHaveLength(2);
  });

  it('says so when there are none, and shows the message when loading fails', () => {
    expect(text(open({ list: [] }).f)).toContain('No festivals yet.');
    TestBed.resetTestingModule();
    expect(open({ list: new Error() }).c.error()).toBe('Offline');
  });

  it('a ready look fills colours, drawing, effect and empty names, keeping names already typed', () => {
    const { c } = open();
    c.startNew();
    c.form.nameEnglish = 'Our Diwali';
    c.usePreset('diwali');

    expect(c.form).toMatchObject({ nameEnglish: 'Our Diwali', nameMarathi: 'दिवाळी', backgroundColor: '#4A0E2E', motif: 'diwali', effect: 'sparkles' });
    expect(c.isPreset('diwali')).toBe(true);
  });

  it('moves the end date with a later start, and says what is still missing', () => {
    const { c } = open();
    c.startNew();
    expect(c.problem()).toContain('name');
    c.form.nameEnglish = 'A'; c.form.nameMarathi = 'अ';
    expect(c.problem()).toContain('dates');
    c.setStart('2027-05-10');
    expect(c.form.endDate).toBe('2027-05-10');
    expect(c.problem()).toBeNull();
    c.form.endDate = '2027-05-09';
    expect(c.problem()).toContain('before');
    c.form.endDate = '2027-08-10';
    expect(c.problem()).toContain('60 days');
    c.form.endDate = '2027-05-11';
    c.form.textColor = 'white';
    expect(c.problem()).toContain('#B71C1C');
  });

  it('warns about dates shared with a published festival and about hard-to-read colours', () => {
    const { c } = open();
    c.startNew();
    c.setStart('2026-12-31');
    expect(c.clash()?.id).toBe('f1');
    c.edit(festival() as never);
    expect(c.clash()).toBeNull();
    expect(c.hardToRead()).toBeNull();
    c.form.backgroundColor = '#FFD400';
    expect(c.hardToRead()).not.toBeNull();
  });

  it('saves a new draft without the fields the server decides', () => {
    const { c, api } = open();
    c.startNew();
    c.usePreset('christmas');
    c.setStart('2027-12-20');

    c.save(false);

    expect(api.post).toHaveBeenCalledTimes(1);
    expect(api.post.mock.calls[0][0]).toBe('/admin/festivals');
    expect(api.post.mock.calls[0][1]).toMatchObject({ nameEnglish: 'Christmas', startDate: '2027-12-20', endDate: '2027-12-20', motif: 'christmas' });
    expect(api.post.mock.calls[0][1]).not.toHaveProperty('status');
    expect(c.open()).toBe(false);
    expect(c.notice()).toContain('saved');
  });

  it('save and publish does both; if publishing fails the saved draft stays open with the reason', () => {
    const ok = open();
    ok.c.edit(draft as never);
    ok.c.save(true);
    expect(ok.api.put).toHaveBeenCalledWith('/admin/festivals/f2', expect.not.objectContaining({ id: 'f2' }));
    expect(ok.api.post).toHaveBeenCalledWith('/admin/festivals/f2/publish');
    expect(ok.c.notice()).toContain('published');

    TestBed.resetTestingModule();
    const refused = open({ post: () => throwError(() => ({ message: 'Christmas is already published.' })) });
    refused.c.edit(draft as never);
    refused.c.save(true);
    expect(refused.c.open()).toBe(true);
    expect(refused.c.editing()?.id).toBe('f2');
    expect(refused.c.error()).toContain('already published');
  });

  it('copy opens next year\'s draft; delete asks first', () => {
    const { c, api, f } = open({ post: () => of({ success: true, data: festival({ id: 'next', status: 'Draft', startDate: '2027-12-20', endDate: '2027-12-31' }) }) });

    c.copy(festival() as never);
    expect(api.post).toHaveBeenCalledWith('/admin/festivals/f1/copy');
    expect(c.editing()?.id).toBe('next');
    expect(c.form.startDate).toBe('2027-12-20');
    c.close();

    f.detectChanges();
    const ask = vi.spyOn(window, 'confirm').mockReturnValue(false);
    buttons(f, 'Delete')[0].click();
    expect(api.delete).not.toHaveBeenCalled();
    ask.mockReturnValue(true);
    buttons(f, 'Delete')[0].click();
    expect(api.delete).toHaveBeenCalledWith('/admin/festivals/f2');
    ask.mockRestore();
  });

  it('switching off and publishing from the list call the server', () => {
    const { c, api } = open();
    c.switchOff(festival() as never);
    c.publish(draft as never);

    expect(api.post).toHaveBeenCalledWith('/admin/festivals/f1/switch-off');
    expect(api.post).toHaveBeenCalledWith('/admin/festivals/f2/publish');
  });

  it('previews the greeting in either language', () => {
    const { c, f } = open();
    c.edit(festival() as never);
    f.detectChanges();

    expect(text(f)).toContain('Merry Christmas');
    buttons(f, 'मराठी')[0].click();
    f.detectChanges();
    expect((f.nativeElement as HTMLElement).querySelector('app-festival-preview strong')?.textContent).toBe('ख्रिसमस');
  });
});
