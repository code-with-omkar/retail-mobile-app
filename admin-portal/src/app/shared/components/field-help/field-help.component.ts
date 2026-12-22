import { ChangeDetectionStrategy, Component, ElementRef, HostListener, Input, inject, signal } from '@angular/core';

let nextId = 0;

/**
 * Small "i" button that shows a help bubble. Opens on hover, keyboard focus or tap and closes on Escape or an outside click,
 * so it works with a mouse, a keyboard, a touch screen and a screen reader (the bubble is linked with aria-describedby).
 */
@Component({
  selector: 'app-field-help',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="wrap" (mouseenter)="hover.set(true)" (mouseleave)="hover.set(false)">
      <button type="button" class="trigger" [attr.aria-label]="'Help: ' + label" [attr.aria-expanded]="visible()" [attr.aria-describedby]="visible() ? tipId : null"
              (click)="toggle($event)" (focus)="hover.set(true)" (blur)="hover.set(false)">i</button>
      @if (visible()) {
        <span class="bubble" role="tooltip" [id]="tipId">
          {{ text }}
          @if (example) { <span class="example">Example: <b>{{ example }}</b></span> }
        </span>
      }
    </span>
  `,
  styles: [`
    :host{display:inline-block;position:relative;vertical-align:middle}
    .wrap{position:relative;display:inline-block}
    .trigger{width:18px;height:18px;border-radius:50%;border:1.5px solid #FFD400;background:transparent;color:#FFD400;font:800 11px/1 'Inter',sans-serif;cursor:help;padding:0;display:grid;place-items:center}
    .trigger:hover,.trigger:focus-visible,.trigger[aria-expanded=true]{background:#FFD400;color:#141118;outline:none}
    .bubble{position:absolute;z-index:20;left:50%;bottom:calc(100% + 8px);transform:translateX(-50%);width:max-content;max-width:min(280px,80vw);padding:10px 12px;border-radius:12px;background:#141118;color:#fff;font:500 12px/1.45 'Inter',sans-serif;text-transform:none;letter-spacing:0;box-shadow:0 10px 30px rgba(0,0,0,.35);white-space:normal;text-align:left}
    .bubble::after{content:'';position:absolute;top:100%;left:50%;margin-left:-6px;border:6px solid transparent;border-top-color:#141118}
    .example{display:block;margin-top:6px;color:#FFF1A8}
    @media (max-width:520px){.bubble{left:0;transform:none}.bubble::after{left:12px}}
  `],
})
export class FieldHelpComponent {
  @Input({ required: true }) text!: string;
  @Input() example?: string;
  @Input() label = 'this field';

  readonly tipId = `field-help-${nextId++}`;
  readonly hover = signal(false);
  private readonly pinned = signal(false);
  private readonly host = inject(ElementRef<HTMLElement>);

  visible = () => this.hover() || this.pinned();

  toggle(event: Event): void {
    event.preventDefault();
    this.pinned.update(open => !open);
  }

  @HostListener('document:keydown.escape')
  close(): void {
    this.pinned.set(false);
    this.hover.set(false);
  }

  @HostListener('document:click', ['$event'])
  outside(event: Event): void {
    if (this.pinned() && !this.host.nativeElement.contains(event.target as Node)) this.pinned.set(false);
  }
}
