import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { OfferCardDesign, chipText, designOf } from './offer-card-designs';
import { MotifComponent } from './motif.component';

/**
 * An offer's festival card, 350 x 176: the festival's colours, countdown chip, English and Marathi name, the offer's own line, a button and a
 * motif. With an uploaded picture the picture is the card and only the chip and the button sit on it. Decorative parts are hidden from screen readers.
 */
@Component({
  selector: 'app-offer-card',
  standalone: true,
  imports: [CommonModule, MotifComponent],
  template: `
    <div class="card" *ngIf="design as d" [style.height]="imageUrl && ratio ? 'auto' : null" [style.aspectRatio]="imageUrl && ratio ? ratio : null" [style.background]="imageUrl ? '#141118' : d.bg" [style.color]="d.ink">
      <img *ngIf="imageUrl" class="art" [src]="imageUrl" alt="" />
      <app-motif *ngIf="!imageUrl" class="motif" [design]="d"></app-motif>
      <div class="text">
        <span class="chip" [style.background]="imageUrl ? 'rgba(20,17,24,0.72)' : d.chipBg" [style.color]="imageUrl ? '#FFFFFF' : d.ink">{{ chip() }}</span>
        <span class="name" *ngIf="!imageUrl">{{ d.name }} <span class="mr" lang="mr" [style.color]="d.muted">{{ d.mr }}</span></span>
        <span class="line" *ngIf="!imageUrl" [style.color]="d.muted">{{ title || 'Your offer line appears here' }}</span>
      </div>
      <span class="cta" [style.background]="d.ctaBg" [style.color]="d.ctaInk">{{ d.cta }} ›</span>
    </div>
  `,
  styles: [`
    :host{display:inline-block}
    .card{width:350px;height:176px;box-sizing:border-box;position:relative;overflow:hidden;border-radius:20px;padding:16px 18px;display:flex;flex-direction:column;justify-content:space-between;font-family:'Inter',sans-serif;font-weight:500}
    .art{position:absolute;inset:0;width:100%;height:100%;object-fit:cover}
    .motif{position:absolute;right:12px;bottom:12px}
    .text{position:relative;display:flex;flex-direction:column;gap:4px;max-width:220px}
    .chip{align-self:flex-start;font-size:10px;font-weight:800;letter-spacing:.06em;border-radius:999px;padding:3px 9px;white-space:nowrap}
    .name{font:800 24px/28px 'Space Grotesk',sans-serif;letter-spacing:-.02em;margin-top:4px}
    .mr{font-size:17px;font-weight:600;letter-spacing:0}
    .line{font-size:13px;line-height:18px;overflow:hidden;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical}
    .cta{position:relative;align-self:flex-start;height:36px;padding:0 16px;border-radius:999px;font-size:13px;font-weight:800;display:flex;align-items:center}
  `],
})
export class OfferCardComponent {
  /** The design key (diwali, ganesh ...). Nothing is drawn for an unknown key. */
  @Input() set designKey(key: string | null | undefined) { this.design = designOf(key); }
  /** The offer's own line (its English title). */
  @Input() title: string | null = null;
  /** A full link to an uploaded card picture, which replaces the built-in artwork. */
  @Input() imageUrl: string | null = null;
  /** When the offer's discount ends, for the countdown chip. */
  @Input() endsAt: string | null = null;

  /** The CSS aspect ratio of an uploaded picture's chosen size; without it the card keeps its own size. */
  @Input() ratio: string | null = null;

  design: OfferCardDesign | null = null;

  chip(): string { return chipText(this.endsAt, new Date(), this.design?.festive !== false); }
}
