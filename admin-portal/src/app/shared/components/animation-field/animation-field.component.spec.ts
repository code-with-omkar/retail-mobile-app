import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { ANIMATION_PLAYER, AnimationFieldComponent, MAX_ANIMATION_BYTES } from './animation-field.component';
import { ApiService } from '../../../core/services/api.service';
import { ConfigService } from '../../../core/services/config.service';

const file = (name = 'a.json', size = 20) => new File([new Uint8Array(size)], name);

function open(post = vi.fn(() => of({ success: true, data: { url: '/media/animations/a.json', width: 1080, height: 1920, seconds: 3, suggestedColor: '#b71c1c' } }))) {
  const stop = vi.fn();
  const play = vi.fn(async () => stop);
  TestBed.configureTestingModule({
    providers: [
      { provide: ApiService, useValue: { post } },
      { provide: ConfigService, useValue: { getBaseUrl: () => 'http://api.test/api' } },
      { provide: ANIMATION_PLAYER, useValue: play },
    ],
  });
  const fixture = TestBed.createComponent(AnimationFieldComponent);
  fixture.detectChanges();
  const c = fixture.componentInstance;
  const urls: (string | null)[] = [], colors: (string | null)[] = [];
  c.urlChange.subscribe(v => urls.push(v));
  c.colorChange.subscribe(v => colors.push(v));
  return { fixture, c, post, play, stop, urls, colors };
}

describe('AnimationFieldComponent', () => {
  it('uploads the file, takes the suggested colour and plays it from the API address', async () => {
    const { c, post, play, urls, colors } = open();

    c.take(file());
    await Promise.resolve();

    expect(post).toHaveBeenCalledWith('/admin/festivals/animation', expect.any(FormData));
    expect(urls).toEqual(['/media/animations/a.json']);
    expect(colors).toEqual(['#B71C1C']);
    expect(play).toHaveBeenCalledWith(expect.anything(), 'http://api.test/media/animations/a.json');
    expect(c.note()).toContain('1080 × 1920');
  });

  it('refuses another kind of file or a large one without asking the server', () => {
    const { c, post } = open();

    c.take(file('a.gif'));
    expect(c.error()).toContain('.json');
    c.take(file('a.json', MAX_ANIMATION_BYTES + 1));
    expect(c.error()).toContain('500 KB');
    expect(post).not.toHaveBeenCalled();
  });

  it('shows why the server refused it, and changes nothing', () => {
    const { c, urls } = open(vi.fn(() => throwError(() => ({ error: { message: 'It uses expressions.' } }))) as never);

    c.take(file());

    expect(c.error()).toBe('It uses expressions.');
    expect(urls).toEqual([]);
  });

  it('removing it stops the preview and clears both values', async () => {
    const { c, stop, urls, colors } = open();
    c.take(file());
    await Promise.resolve();

    c.remove();

    expect(stop).toHaveBeenCalled();
    expect(urls.at(-1)).toBeNull();
    expect(colors.at(-1)).toBeNull();
  });
});
