import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { PICTURE_SIZES, sizeOf } from './picture-sizes';

/** Picks the shape a picture or animation is shown in. Each tile draws its own shape. */
@Component({
  selector: 'app-size-picker',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="sizes" role="radiogroup" aria-label="Picture size">
      <button type="button" role="radio" class="size" *ngFor="let s of sizes" [class.on]="chosen === s.key" [attr.aria-checked]="chosen === s.key" (click)="pick(s.key)">
        <span class="box"><i [style.aspectRatio]="s.ratio"></i></span><b>{{ s.name }}</b><small>{{ s.pixels }}</small>
      </button>
    </div>
  `,
  styles: [`
    .sizes{display:grid;grid-template-columns:repeat(auto-fill,minmax(110px,1fr));gap:8px}
    .size{display:grid;justify-items:center;gap:3px;border:2px solid rgba(20,17,24,.18);border-radius:14px;background:#fff;color:#141118;padding:8px;cursor:pointer;font:700 12px 'Plus Jakarta Sans',sans-serif}
    .size.on{border-color:#141118;box-shadow:0 0 0 2px #FFD400}
    .box{height:46px;display:grid;place-items:center}
    .box i{display:block;height:100%;max-width:90px;background:#E9E4FF;border:1px solid #8B7BE0;border-radius:4px}
    .size:first-child .box i{height:30px}
    small{font-size:10px;color:#5E5A66}
  `],
})
export class SizePickerComponent {
  readonly sizes = PICTURE_SIZES;
  @Input() value: string | null | undefined = null;
  @Input() fallback: 'banner' | 'wide' = 'banner';
  @Output() valueChange = new EventEmitter<string>();

  get chosen() { return sizeOf(this.value, this.fallback).key; }
  pick(key: string) { this.valueChange.emit(key); }
}
