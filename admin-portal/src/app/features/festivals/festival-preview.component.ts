import { Component, Input, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { MotifComponent } from '../../shared/components/offer-card/motif.component';
import { designOf } from '../../shared/components/offer-card/offer-card-designs';
import { FestivalForm, readableOn } from './festival.model';

/** How Home will roughly look during the festival, on a phone frame. Switches between English and Marathi. */
@Component({
  selector: 'app-festival-preview',
  standalone: true,
  imports: [CommonModule, MotifComponent],
  template: `
    <div class="languages" role="group" aria-label="Preview language">
      <button type="button" [class.on]="!marathi()" [attr.aria-pressed]="!marathi()" (click)="marathi.set(false)">English</button>
      <button type="button" [class.on]="marathi()" [attr.aria-pressed]="marathi()" (click)="marathi.set(true)">मराठी</button>
    </div>
    <div class="phone" [class.compact]="compact">
      <div class="screen">
        <div class="effect" *ngIf="form.effect !== 'none'" [ngClass]="form.effect" aria-hidden="true">
          <i *ngFor="let p of particles" [style.left.%]="p.left" [style.animation-delay.s]="p.delay" [style.background]="p.accent ? form.accentColor : form.textColor"></i>
        </div>
        <div class="banner" [style.background]="form.backgroundColor" [style.color]="form.textColor">
          <img *ngIf="imageUrl; else drawn" [src]="imageUrl" alt="Banner picture" />
          <ng-template #drawn><app-motif class="motif" *ngIf="design() as d" [design]="d" [size]="84"></app-motif></ng-template>
          <div class="words" [class.over]="imageUrl" [attr.lang]="marathi() ? 'mr' : 'en'">
            <strong>{{ greeting() }}</strong>
            <span>{{ line() }}</span>
            <span class="cta" [style.background]="form.accentColor" [style.color]="onAccent()">{{ marathi() ? 'खरेदी करा' : 'Shop now' }}</span>
          </div>
        </div>
        <div class="tiles" aria-hidden="true"><b *ngFor="let n of [1, 2, 3, 4]" [style.border-color]="form.accentColor"></b></div>
        <div class="rows" aria-hidden="true"><b></b><b></b></div>
      </div>
    </div>
    <p *ngIf="!compact">A guide only. The app draws the final screen.</p>
  `,
  styles: [`
    :host{display:grid;gap:10px;justify-items:center}
    .languages{display:flex;gap:6px}
    .languages button{border:1px solid rgba(20,17,24,.25);border-radius:999px;background:#fff;color:#141118;padding:6px 14px;font:800 12px 'Plus Jakarta Sans',sans-serif;cursor:pointer}
    .languages button.on{background:#141118;color:#FFD400}
    .phone{width:270px;border:8px solid #141118;border-radius:34px;overflow:hidden;background:#fff}
    .screen{position:relative;height:470px;background:#F7F6FA;overflow:hidden;display:grid;gap:14px;align-content:start;padding:12px}
    .banner{position:relative;min-height:128px;border-radius:18px;overflow:hidden;display:flex;align-items:flex-end}
    .banner img{position:absolute;inset:0;width:100%;height:100%;object-fit:cover}
    .motif{position:absolute;right:6px;bottom:6px}
    .words{position:relative;display:grid;gap:4px;padding:14px;max-width:170px;justify-items:start}
    .words.over{background:rgba(20,17,24,.55);color:#fff;max-width:none;width:100%}
    strong{font:800 18px/22px 'Space Grotesk',sans-serif;overflow-wrap:anywhere}
    .words span{font-size:11px;line-height:15px;overflow-wrap:anywhere}
    .words .cta{font-weight:800;border-radius:999px;padding:5px 12px;margin-top:4px}
    .tiles{display:grid;grid-template-columns:repeat(4,1fr);gap:10px}
    .tiles b{aspect-ratio:1;border-radius:50%;background:#fff;border:3px solid}
    .rows{display:grid;grid-template-columns:1fr 1fr;gap:10px}
    .rows b{height:120px;border-radius:14px;background:#fff;border:1px solid rgba(20,17,24,.1)}
    .effect{position:absolute;inset:0;pointer-events:none;z-index:2}
    .effect i{position:absolute;top:-14px;width:8px;height:8px;opacity:.9;animation:fall 6s linear infinite}
    .petals i{width:10px;height:13px;border-radius:60% 0 60% 0}
    .sparkles i{width:7px;height:7px;transform:rotate(45deg);box-shadow:0 0 6px 1px rgba(255,201,77,.9)}
    .confetti i{width:6px;height:11px;border-radius:1px}
    @keyframes fall{to{translate:18px 500px;rotate:320deg}}
    @media(prefers-reduced-motion:reduce){.effect i{animation:none;top:60px}}
    p{margin:0;font-size:11px;color:var(--muted)}
    .phone.compact{border:0;border-radius:18px;background:transparent}
    .compact .screen{height:auto;padding:0;background:transparent}
    .compact .effect,.compact .tiles,.compact .rows{display:none}
  `],
})
export class FestivalPreviewComponent {
  @Input({ required: true }) form!: FestivalForm;
  /** A full link to the uploaded banner picture. */
  @Input() imageUrl: string | null = null;
  /** Only the banner, for use inside another form. */
  @Input() compact = false;

  readonly marathi = signal(false);
  readonly particles = Array.from({ length: 14 }, (_, i) => ({ left: (i * 37) % 96, delay: -((i * 1.7) % 6), accent: i % 3 !== 0 }));

  /** The drawing, on the chosen background. */
  design() {
    const d = designOf(this.form.motif);
    return d ? { ...d, bg: this.form.backgroundColor } : null;
  }

  onAccent() { return readableOn(this.form.accentColor); }

  greeting() {
    const f = this.form;
    return this.marathi() ? f.greetingMarathi || f.nameMarathi || 'सणाचे नाव' : f.greetingEnglish || f.nameEnglish || 'Festival name';
  }

  line() { return (this.marathi() ? this.form.lineMarathi : this.form.lineEnglish) ?? ''; }
}
