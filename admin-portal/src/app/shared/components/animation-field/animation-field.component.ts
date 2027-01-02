import { CommonModule } from '@angular/common';
import { AfterViewInit, Component, ElementRef, EventEmitter, InjectionToken, Input, OnChanges, OnDestroy, Output, SimpleChanges, ViewChild, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../../core/services/api.service';
import { ConfigService } from '../../../core/services/config.service';

export const MAX_ANIMATION_BYTES = 500 * 1024;
const MB = 1024 * 1024;

/** What a file is, from its name; the server checks the contents. */
export type MediaKind = 'lottie' | 'package' | 'picture' | 'video';
export const kindOfName = (name: string): MediaKind | null => {
  const extension = name.toLowerCase().split('.').pop() ?? '';
  return extension === 'json' ? 'lottie' : extension === 'lottie' ? 'package' : ['gif', 'png', 'jpg', 'jpeg', 'webp'].includes(extension) ? 'picture' : extension === 'mp4' ? 'video' : null;
};
/** The largest file of each kind, as the server allows. */
export const LIMITS: Record<MediaKind, { bytes: number; text: string }> = {
  lottie: { bytes: MAX_ANIMATION_BYTES, text: '500 KB' }, package: { bytes: MAX_ANIMATION_BYTES, text: '500 KB' }, picture: { bytes: 2 * MB, text: '2 MB' }, video: { bytes: 5 * MB, text: '5 MB' },
};

/** The colour at the top left of a picture or the first picture of a video, to paint around it; null when it cannot be read. */
export async function sampleColor(file: File, kind: MediaKind): Promise<string | null> {
  try {
    if (kind !== 'picture' && kind !== 'video') return null;
    const address = URL.createObjectURL(file);
    try {
      const source: CanvasImageSource = kind === 'picture' ? await new Promise<HTMLImageElement>((ok, no) => { const i = new Image(); i.onload = () => ok(i); i.onerror = no; i.src = address; }) : await new Promise<HTMLVideoElement>((ok, no) => { const v = document.createElement('video'); v.muted = true; v.onloadeddata = () => ok(v); v.onerror = no; v.src = address; });
      const canvas = document.createElement('canvas');
      canvas.width = canvas.height = 1;
      const context = canvas.getContext('2d');
      if (!context) return null;
      context.drawImage(source, 0, 0, 4, 4, 0, 0, 1, 1);
      const [r, g, b, a] = context.getImageData(0, 0, 1, 1).data;
      return a < 200 ? null : '#' + [r, g, b].map(v => v.toString(16).padStart(2, '0')).join('').toUpperCase();
    } finally {
      URL.revokeObjectURL(address);
    }
  } catch {
    return null;
  }
}

/** Plays the animation at `path` inside `container`; the returned function stops and removes it. */
export type AnimationPlayer = (container: HTMLElement, path: string) => Promise<() => void>;

/** The light player draws only what is in the file: it cannot run script. Loaded only when a preview is shown. Tests replace it. */
export const ANIMATION_PLAYER = new InjectionToken<AnimationPlayer>('animation player', {
  providedIn: 'root',
  factory: () => async (container: HTMLElement, path: string) => {
    const lottie = (await import('lottie-web/build/player/lottie_light')).default;
    const animation = lottie.loadAnimation({ container, path, renderer: 'svg', loop: true, autoplay: true, rendererSettings: { preserveAspectRatio: 'xMidYMid meet' } });
    return () => animation.destroy();
  },
});

interface Uploaded { url: string; width: number; height: number; seconds: number; suggestedColor: string | null; }

const FORMATS = 'Lottie (.json, .lottie), GIF, WebP, PNG, JPEG or MP4';

/**
 * One Lottie (.json) animation with the colour painted around it, previewed in the shape of the place it will appear. The colour is suggested
 * from the file and can be changed.
 */
@Component({
  selector: 'app-animation-field',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="card">
      <div class="head"><strong>{{ label }}</strong><small>{{ hint }}</small></div>
      <div class="body">
        <figure [class.tall]="tall" [style.aspectRatio]="shape" [style.background]="url ? (color || fallback) : null">
          <div #stage class="stage" [hidden]="kind() !== 'lottie'"></div>
          <video class="stage" *ngIf="kind() === 'video' && url" [src]="full(url)" muted loop autoplay playsinline></video>
          <img class="stage" *ngIf="kind() === 'picture' && url" [src]="full(url)" alt="" />
          <span class="empty" *ngIf="!url">No animation</span>
        </figure>
        <div class="controls">
          <label class="choose">{{ busy() ? 'Uploading…' : url ? 'Replace file' : 'Choose file' }}<input type="file" accept=".json,.lottie,.gif,.png,.jpg,.jpeg,.webp,.mp4" [disabled]="busy()" (change)="picked($event)" /></label>
          <ng-container *ngIf="url">
            <label class="colour">Colour around it<span><input type="color" [attr.aria-label]="label + ' colour'" [ngModel]="color || fallback" [ngModelOptions]="{ standalone: true }" (ngModelChange)="setColor($event)" /><code>{{ color || fallback }}</code></span></label>
            <button type="button" class="remove" [disabled]="busy()" (click)="remove()">Remove animation</button>
          </ng-container>
          <small *ngIf="note()">{{ note() }}</small>
          <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .card{display:grid;gap:8px;color:var(--ink)}
    .head{display:grid;gap:2px;font-size:12px}
    small{color:var(--muted);font-size:11px}
    .body{display:flex;gap:12px;flex-wrap:wrap;align-items:flex-start}
    figure{margin:0;position:relative;width:240px;border:1px solid var(--line);border-radius:16px;background:#fff;overflow:hidden}
    figure.tall{width:130px}
    .stage{position:absolute;inset:0;width:100%;height:100%;object-fit:contain}
    .empty{position:absolute;inset:0;display:grid;place-items:center;font-size:11px;color:#5E5A66}
    .controls{display:grid;gap:8px;justify-items:start;font-size:12px}
    .choose{position:relative;border:1px solid var(--ink);border-radius:999px;padding:7px 16px;font-size:11px;font-weight:800;background:#fff;color:#141118;cursor:pointer}
    .choose input{position:absolute;opacity:0;width:1px;height:1px}
    .choose:focus-within{outline:2px solid var(--ink);outline-offset:2px}
    .colour{display:grid;gap:4px;font-weight:700}
    .colour span{display:flex;gap:8px;align-items:center}
    .remove{border:0;background:none;color:var(--danger);font:700 11px inherit;cursor:pointer;padding:0}
    .error{margin:0;color:var(--danger);font-weight:700}
  `],
})
export class AnimationFieldComponent implements OnChanges, AfterViewInit, OnDestroy {
  @Input() label = 'Animation';
  @Input() hint = '';
  /** The shape of the place it appears in, as CSS writes it (for example `9 / 16`). */
  @Input() shape = '2 / 1';
  @Input() tall = false;
  @Input() url: string | null | undefined = null;
  @Input() color: string | null | undefined = null;
  /** Used when the file suggests no colour. */
  @Input() fallback = '#141118';
  @Output() urlChange = new EventEmitter<string | null>();
  @Output() colorChange = new EventEmitter<string | null>();
  @ViewChild('stage') stage?: ElementRef<HTMLElement>;

  private readonly api = inject(ApiService);
  private readonly config = inject(ConfigService);
  private readonly play = inject(ANIMATION_PLAYER);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly note = signal<string | null>(null);
  private stop?: () => void;
  private asked = 0;

  ngAfterViewInit() { this.show(); }
  ngOnChanges(changes: SimpleChanges) { if (changes['url'] && !changes['url'].firstChange) this.show(); }
  ngOnDestroy() { this.asked++; this.stop?.(); }

  picked(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (file) this.take(file);
  }

  take(file: File) {
    if (this.busy()) return;
    this.error.set(null); this.note.set(null);
    const kind = kindOfName(file.name);
    if (!kind) { this.error.set('Choose a ' + FORMATS + ' file.'); return; }
    if (file.size > LIMITS[kind].bytes) { this.error.set(`A ${kind === 'video' ? 'video' : kind === 'picture' ? 'picture or GIF' : 'Lottie file'} must be ${LIMITS[kind].text} or smaller.`); return; }
    const data = new FormData();
    data.append('file', file);
    this.busy.set(true);
    this.api.post<Uploaded>('/admin/festivals/animation', data).subscribe({
      next: async r => {
        const made = r.data;
        if (!made) { this.busy.set(false); this.error.set('Could not upload the animation.'); return; }
        // A Lottie file names its own colour; for a picture or video it is taken from the top left corner.
        const colour = made.suggestedColor ?? await sampleColor(file, kind) ?? this.fallback;
        this.busy.set(false);
        this.note.set(made.width > 0 ? `${made.width} × ${made.height}${made.seconds > 0 ? ', ' + made.seconds + ' s' : ''}` : null);
        this.url = made.url;
        this.urlChange.emit(made.url);
        this.setColor(colour);
        this.show();
      },
      error: e => { this.busy.set(false); this.error.set(e?.error?.message ?? e?.message ?? 'Could not upload the animation.'); },
    });
  }

  setColor(value: string) {
    this.color = value.toUpperCase();
    this.colorChange.emit(this.color);
  }

  remove() {
    this.url = null; this.color = null; this.note.set(null); this.error.set(null);
    this.urlChange.emit(null); this.colorChange.emit(null);
    this.stop?.(); this.stop = undefined; this.asked++;
  }

  /** What the saved file is, from its address. */
  kind(): 'lottie' | 'picture' | 'video' | null {
    const kind = this.url ? kindOfName(this.url) : null;
    return kind === 'package' ? 'lottie' : kind;
  }

  full(url: string): string { return url.startsWith('/') ? this.config.getBaseUrl().replace(/\/api\/?$/, '') + url : url; }

  private show() {
    const request = ++this.asked;
    this.stop?.(); this.stop = undefined;
    const url = this.url, container = this.stage?.nativeElement;
    if (!url || !container || this.kind() !== 'lottie') return;
    this.play(container, this.full(url)).then(
      stop => { if (request === this.asked) this.stop = stop; else stop(); },
      () => { if (request === this.asked) this.error.set('The preview could not be played.'); },
    );
  }
}
