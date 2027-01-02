import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { ANIMATION_PLAYER, AnimationFieldComponent, MAX_ANIMATION_BYTES, kindOfName } from './animation-field.component';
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

describe('kindOfName', () => {
  it('knows the formats by their ending and nothing else', () => {
    expect(['a.JSON', 'a.lottie', 'a.Gif', 'a.webp', 'a.jpeg', 'b.mp4', 'a.exe', 'a'].map(kindOfName)).toEqual(['lottie', 'package', 'picture', 'picture', 'picture', 'video', null, null]);
  });
});

describe('AnimationFieldComponent', () => {
  it('uploads the file, takes the suggested colour and plays it from the API address', async () => {
    const { c, post, play, urls, colors } = open();

    c.take(file());
    await new Promise(r => setTimeout(r));

    expect(post).toHaveBeenCalledWith('/admin/festivals/animation', expect.any(FormData));
    expect(urls).toEqual(['/media/animations/a.json']);
    expect(colors).toEqual(['#B71C1C']);
    await new Promise(r => setTimeout(r));
    expect(play).toHaveBeenCalledWith(expect.anything(), 'http://api.test/media/animations/a.json');
    expect(c.note()).toContain('1080 × 1920');
  });

  it('a picture or video gets its colour from the file when the server names none', async () => {
    const { c, colors } = open(vi.fn(() => of({ success: true, data: { url: '/media/animations/a.gif', width: 0, height: 0, seconds: 0, suggestedColor: null } })) as never);

    c.take(file('a.gif'));
    await new Promise(r => setTimeout(r));

    expect(c.url).toBe('/media/animations/a.gif');
    expect(c.kind()).toBe('picture');
    expect(colors).toEqual(['#141118']); // no canvas here: the field's own colour
  });

  it('refuses another kind of file or a large one without asking the server', () => {
    const { c, post } = open();

    c.take(file('a.exe'));
    expect(c.error()).toContain('MP4');
    c.take(file('a.json', MAX_ANIMATION_BYTES + 1));
    expect(c.error()).toContain('500 KB');
    c.take(file('a.gif', 2 * 1024 * 1024 + 1));
    expect(c.error()).toContain('2 MB');
    c.take(file('a.mp4', 5 * 1024 * 1024 + 1));
    expect(c.error()).toContain('5 MB');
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
    await new Promise(r => setTimeout(r, 5));

    c.remove();

    expect(stop).toHaveBeenCalled();
    expect(urls.at(-1)).toBeNull();
    expect(colors.at(-1)).toBeNull();
  });
});
