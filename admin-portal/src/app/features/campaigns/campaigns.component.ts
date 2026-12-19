import { AnimationFieldComponent } from '../../shared/components/animation-field/animation-field.component';
import { LoaderComponent } from '../../shared/components/loader/loader.component';
import { Component, OnInit, inject, signal, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { FileUploadComponent } from '../../shared/components/file-upload/file-upload.component';
import { PhonePreviewComponent } from '../../shared/components/phone-preview/phone-preview.component';
import { CellDirective, DataColumn, DataTableComponent } from '../../shared/components/data-table/data-table.component';
import { DEFAULT_PAGE_SIZE, PaginationComponent, pageCount } from '../../shared/components/pagination/pagination.component';
import { SidePanelComponent } from '../../shared/components/side-panel/side-panel.component';
import { FilterLayoutComponent } from '../../shared/components/filter-layout/filter-layout.component';
import { FilterGroup, Selection, facets, filterState } from '../../shared/components/filter-layout/filter-state';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { ConfigService } from '../../core/services/config.service';
import { Role, Store } from '../../core/models/domain.model';
import { OfferCardComponent } from '../../shared/components/offer-card/offer-card.component';
import { FestivalPreviewComponent } from '../festivals/festival-preview.component';
import { FestivalForm } from '../festivals/festival.model';
import { OFFER_CARD_DESIGNS, designOf } from '../../shared/components/offer-card/offer-card-designs';
import { SizePickerComponent } from '../../shared/components/size-picker/size-picker.component';
import { sizeHint, sizeOf } from '../../shared/components/size-picker/picture-sizes';
import { CARD_ANIMATIONS, animationName } from '../../shared/components/offer-card/card-extras';

interface StartPayment { keyId: string; providerOrderId: string; amountPaise: number; currency: string; orderNumber: string; }
interface OfferFees { defaultPaise: number; loadPaise: number; stores: { storeId: string; name: string; overridePaise: number | null; effectivePaise: number }[]; }
declare const Razorpay: any;

interface Campaign {
  id: string;
  pictureShape?: string | null;
  bannerSize?: 'full' | 'half';
  bannerOrder?: number;
  showCountdown?: boolean;
  cardDesign?: string | null;
  ribbon?: string | null;
  animation?: string | null;
  cardAnimationUrl?: string | null;
  cardAnimationColor?: string | null;
  titleEn: string;
  bodyEn: string;
  titleMr?: string | null;
  bodyMr?: string | null;
  startsAt: string;
  status: 'Scheduled' | 'AwaitingPayment' | 'Sent' | 'Cancelled';
  feePaise: number;
  recipientCount: number;
  createdAt: string;
  stores: { id: string; name: string }[];
  allStores: boolean;
  imageUrl?: string | null;
  discountPercent: number;
  endsAt?: string | null;
  notify: boolean;
  showOnLoad: boolean;
  showOnWelcome?: boolean;
  festivalName?: string | null;
  products: { id: string; name: string }[];
}

/** A festival as `/festivals` returns it. */
type FestivalChoice = FestivalForm & { id: string };
interface ProductChoice { id: string; name: string; price: number; imageUrl?: string | null; }

/**
 * Offers and announcements for customers. An administrator picks the stores an offer is from (none picked means every store); store staff
 * announce for their own store. An offer is written once (English, and Marathi if you want), given a start time, and sent to the customers
 * of those stores when that time comes (customers cannot switch offers off). A scheduled offer can be cancelled; one already sent cannot be taken back.
 */
@Component({
  selector: 'app-campaigns',
  standalone: true,
  imports: [CommonModule, FormsModule, OfferCardComponent, FileUploadComponent, PhonePreviewComponent, DataTableComponent, CellDirective, PaginationComponent, SidePanelComponent, LoaderComponent, FilterLayoutComponent, FestivalPreviewComponent, AnimationFieldComponent, SizePickerComponent],
  template: `
    <section class="page">
      <div class="top"><div><h2>Offers</h2>
      <p class="muted">Offers and announcements shown in the customer app. Customers cannot switch offers off; order and payment messages are always sent too.</p></div><div class="top-actions"><button type="button" class="ghost" *ngIf="isAdmin()" (click)="feesOpen.set(true)">Offer fees</button><button type="button" class="primary" (click)="creating.set(true)">＋ New offer</button></div></div>



      <ng-container *ngIf="!creating() && !feesOpen() && !editing()">
        <p class="error banner-line" role="alert" *ngIf="error()">{{ error() }}</p>
        <p class="notice banner-line" role="status" *ngIf="notice()">{{ notice() }}</p>
      </ng-container>

      <app-filter-layout [fill]="true" [groups]="groups()" [selected]="filters.selected()" (selectedChange)="onFilters($event)" (cleared)="clearFilters()">
        <app-loader *ngIf="loading()" message="Loading offers…"></app-loader>
        <p *ngIf="!loading() && campaigns().length === 0">No offers yet.</p>
        <ng-container *ngIf="campaigns().length">
          <app-data-table [columns]="columns" [rows]="pageRows()" [startIndex]="(shownPage() - 1) * pageSize()" [activeId]="editing()?.id ?? null" minWidth="900px">
            <ng-template appCell="offer" let-c>
              <div class="offer-cell">
                <img class="thumb" *ngIf="c.imageUrl; else noPicture" [src]="img(c.imageUrl)" alt="" /><ng-template #noPicture><span class="thumb blank" aria-hidden="true">%</span></ng-template>
                <div class="what">
                  <strong>{{ c.titleEn }}</strong>
                  <small class="line" *ngIf="c.bodyEn">{{ c.bodyEn }}</small>
                  <span class="tags">
                    <span class="tag deal" *ngIf="c.discountPercent > 0" [title]="productNames(c)">{{ c.discountPercent }}% off · {{ c.products.length }} {{ c.products.length === 1 ? 'product' : 'products' }}</span>
                    <span class="tag live" *ngIf="isRunning(c)">Discount on now</span>
                    <span class="tag" *ngIf="c.showOnLoad">Pop-up</span>
                    <span class="tag" *ngIf="c.showOnWelcome">Welcome screen</span>
                    <span class="tag" *ngIf="c.festivalName">Festival theme: {{ c.festivalName }}</span>
                    <span class="tag" *ngIf="c.cardDesign && !c.festivalName">Card design: {{ designName(c.cardDesign) }}</span>
                    <span class="tag" *ngIf="c.ribbon">Ribbon: {{ c.ribbon }}</span>
                    <span class="tag" *ngIf="c.animation">Animation: {{ animationLabel(c.animation) }}</span>
                    <span class="tag quiet" *ngIf="!c.notify">No notification</span>
                  </span>
                </div>
              </div>
            </ng-template>
            <ng-template appCell="when" let-c>{{ c.startsAt | date:'d MMM, h:mm a' }}<small *ngIf="c.discountPercent > 0 && c.endsAt">Ends {{ c.endsAt | date:'d MMM, h:mm a' }}</small></ng-template>
            <ng-template appCell="status" let-c><span class="badge" [ngClass]="'badge-' + c.status.toLowerCase()">{{ c.status === 'AwaitingPayment' ? 'Awaiting payment' : c.status }}</span></ng-template>
            <ng-template appCell="sent" let-c>{{ c.status === 'Sent' && c.notify ? c.recipientCount + ' customers' : '—' }}</ng-template>
            <ng-template appCell="action" let-c><span class="actions"><button class="act" *ngIf="isRunning(c) && canCancel(c)" [disabled]="busy()" (click)="endDiscount(c)">End discount now</button><button class="act pay" *ngIf="c.status === 'AwaitingPayment' && canCancel(c)" [disabled]="busy()" (click)="pay(c)">Pay {{ rupees(c.feePaise) }}</button><button class="act" *ngIf="(c.status === 'Scheduled' || c.status === 'AwaitingPayment') && canCancel(c)" [disabled]="busy()" (click)="cancel(c)">Cancel</button><button class="act" *ngIf="canReschedule(c)" [disabled]="busy()" (click)="startSchedule(c)">Edit schedule</button><button class="act" *ngIf="isAdmin() && c.status !== 'Cancelled'" [disabled]="busy()" (click)="startEdit(c)">Change card</button><button class="act" *ngIf="canCancel(c)" [disabled]="busy()" (click)="remove(c)">Remove offer</button></span></ng-template>
          </app-data-table>
          <app-pagination [page]="shownPage()" [pageSize]="pageSize()" [total]="shown().length" (pageChange)="page.set($event)" (pageSizeChange)="pageSize.set($event)"></app-pagination>
        </ng-container>
        <app-side-panel [wide]="true" [open]="!!editing()" [title]="'Change card · ' + (editing()?.titleEn ?? '')" (closed)="editing.set(null)">
          <ng-container *ngIf="editing() as c">
            <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
            <div class="with-preview">
              <div class="offer-form">
                <section class="step">
                  <header><span class="n">1</span><div><h3>Design</h3><p>The card on the customers' home screen.</p></div></header>
                  <div class="design-grid" role="radiogroup" aria-label="Card design">
                    <button type="button" class="design-tile" role="radio" [attr.aria-checked]="!editDesign" [class.on]="!editDesign" (click)="editDesign = ''"><span class="swatch plain"></span>Plain</button>
                    <button type="button" class="design-tile" role="radio" *ngFor="let d of designs" [attr.aria-checked]="editDesign === d.key" [class.on]="editDesign === d.key" (click)="editDesign = d.key"><span class="swatch" [style.background]="d.bg"></span>{{ d.name }}</button>
                  </div>
                  <label class="check" *ngIf="c.imageUrl"><input type="checkbox" [(ngModel)]="editKeepPicture" name="editKeepPicture" /> Keep the uploaded picture</label>
                  <label>Banner width on Home<select name="editBannerSize" [(ngModel)]="editBannerSize"><option value="full">Full row</option><option value="half">Half row</option></select></label>
                  <label>Banner order (lower first)<input type="number" name="editBannerOrder" [(ngModel)]="editBannerOrder" min="-999" max="999" /></label>
                  <p class="muted-card">Picture and animation size: <strong>{{ shapeHint(editShape) }}</strong></p>
                  <app-size-picker [value]="editShape" (valueChange)="editShape = $event"></app-size-picker>
                  <label class="check" *ngIf="c.discountPercent > 0 && c.endsAt"><input type="checkbox" name="editCountdown" [(ngModel)]="editCountdown" /> Show a sale countdown in the app</label>
                  <app-offer-card *ngIf="editDesign" [ratio]="shapeRatio(editShape)" [designKey]="editDesign" [title]="c.titleEn" [imageUrl]="editKeepPicture && c.imageUrl ? img(c.imageUrl) : null" [endsAt]="c.endsAt || null"></app-offer-card>
                </section>
                <section class="step">
                  <header><span class="n">2</span><div><h3>Extras</h3><p>All optional.</p></div></header>
                  <div class="two"><label>Ribbon (up to 20 characters)<input [(ngModel)]="editRibbon" name="editRibbon" maxlength="20" placeholder="e.g. HOT DEAL" /></label><label>Animation when the offer is opened<select [(ngModel)]="editAnimation" name="editAnimation"><option value="">None</option><option *ngFor="let a of animations" [value]="a.key">{{ a.name }}</option></select></label></div>
                  <div class="colour-row"><label>Offer colour<input type="color" name="editCardColor" aria-label="Offer colour" [ngModel]="editCardColor || '#FFE680'" (ngModelChange)="editCardColor = $event.toUpperCase()" /></label><code>{{ editCardColor || 'Default' }}</code><button type="button" class="act ghost" *ngIf="editCardColor" (click)="editCardColor = null">Use the default colour</button></div>
                  <p class="muted-card">The top of the customer's Home takes this colour while the offer is in front, and so do the offer's product block and strip.</p>
                  <app-animation-field label="Card animation, picture or video (optional)" [hint]="'Lottie (.json, .lottie), GIF, WebP, PNG, JPEG or MP4, ' + shapeHint(editShape) + '. Shown on the offer card and the offer page; the card above shows if it cannot play.'" [shape]="shapeRatio(editShape)" [(url)]="editCardUrl" [(color)]="editCardColor"></app-animation-field>
                </section>
              </div>
              <app-phone-preview [offer]="editPreview(c)"></app-phone-preview>
            </div>
          </ng-container>
          <div class="foot" panelActions><button type="button" class="act ghost" [disabled]="busy()" (click)="editing.set(null)">Close</button><button type="button" class="primary" [disabled]="busy()" (click)="saveCard()">{{ busy() ? 'Saving…' : 'Save card' }}</button></div>
        </app-side-panel>
        <app-side-panel [open]="!!scheduling()" [title]="'Edit schedule · ' + (scheduling()?.titleEn ?? '')" (closed)="scheduling.set(null)">
          <ng-container *ngIf="scheduling() as c">
            <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
            <label>Starts at<input type="datetime-local" name="schedStart" [(ngModel)]="schedStart" [disabled]="c.status === 'Sent'" /></label>
            <p class="muted-card" *ngIf="c.status === 'Sent'">This offer was already sent, so its start cannot change.</p>
            <label *ngIf="c.discountPercent > 0">Discount ends at<input type="datetime-local" name="schedEnd" [(ngModel)]="schedEnd" /></label>
            <p class="muted-card" *ngIf="c.discountPercent > 0">A discount can run for up to 90 days.</p>
          </ng-container>
          <div class="foot" panelActions><button type="button" class="act ghost" [disabled]="busy()" (click)="scheduling.set(null)">Close</button><button type="button" class="primary" [disabled]="busy()" (click)="saveSchedule()">{{ busy() ? 'Saving…' : 'Save schedule' }}</button></div>
        </app-side-panel>
      </app-filter-layout>

      <app-side-panel [wide]="true" [open]="creating()" [title]="'New offer'" (closed)="creating.set(false)">
        <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
        <div class="with-preview">
        <form class="offer-form" id="offerForm" (ngSubmit)="create()" #f="ngForm">
          <section class="step">
            <header><span class="n">1</span><div><h3>The offer</h3><p>What customers read.</p></div></header>
            <label>Title (English)<input name="titleEn" [(ngModel)]="titleEn" maxlength="160" required placeholder="e.g. Diwali sweets sale" /></label>
            <label class="check"><input type="checkbox" name="notify" [(ngModel)]="notify" /> Send a notification to customers (switch off for a discount that just runs quietly)</label>
            <label>Message (English)<textarea name="bodyEn" [(ngModel)]="bodyEn" maxlength="500" rows="3" [required]="notify" placeholder="A short line customers will see"></textarea></label>
            <details class="more">
              <summary>Marathi text (optional)</summary>
              <label>Title (Marathi, optional)<input name="titleMr" [(ngModel)]="titleMr" maxlength="160" /></label>
              <label>Message (Marathi, optional)<textarea name="bodyMr" [(ngModel)]="bodyMr" maxlength="500" rows="3"></textarea></label>
            </details>
          </section>

          <section class="step">
            <header><span class="n">2</span><div><h3>Who gets it</h3><p>Everyone sees it, and a festival look if it fits.</p></div></header>
            <p class="muted-card" *ngIf="isAdmin()">An offer is shown to every customer in the app, in every store.</p>
            <p class="muted-card" *ngIf="!isAdmin()">This offer is shown to every customer in the app, in every store.</p>
            <fieldset class="group" *ngIf="festivals().length">
              <legend>Festival theme (optional)</legend>
              <label>Festival<select name="festivalId" [ngModel]="festivalId()" (ngModelChange)="chooseFestival($event)"><option value="">No festival</option><option *ngFor="let f of festivals()" [value]="f.id">{{ f.nameEnglish }} ({{ f.startDate | date:'d MMM' }} to {{ f.endDate | date:'d MMM' }})</option></select></label>
              <ng-container *ngIf="festival() as f">
                <p class="muted-card">The offer wears this festival's look. Its dates must be inside {{ f.startDate | date:'d MMM y' }} to {{ f.endDate | date:'d MMM y' }}. Leave "Send at" empty to start now, or with the festival if it has not begun.</p>
                <p class="error" role="alert" *ngIf="outsideFestival() as outside">{{ outside }}</p>
                <app-festival-preview [compact]="true" [form]="f" [imageUrl]="f.imageUrl ? img(f.imageUrl) : null"></app-festival-preview>
              </ng-container>
            </fieldset>
          </section>

          <section class="step">
            <header><span class="n">3</span><div><h3>How it looks</h3><p>The card on the customers' home screen.</p></div></header>
            <fieldset class="group" *ngIf="isAdmin() && !festivalId()">
              <legend>Card design (optional)</legend>
              <div class="design-grid" role="radiogroup" aria-label="Card design">
                <button type="button" class="design-tile" role="radio" [attr.aria-checked]="!cardDesign" [class.on]="!cardDesign" (click)="cardDesign = ''"><span class="swatch plain"></span>Plain</button>
                <button type="button" class="design-tile" role="radio" *ngFor="let d of designs" [attr.aria-checked]="cardDesign === d.key" [class.on]="cardDesign === d.key" (click)="cardDesign = d.key"><span class="swatch" [style.background]="d.bg"></span>{{ d.name }}</button>
              </div>
              <p class="muted-card">A festival design draws the festival's colours, its English and Marathi name, your offer title as the line, a countdown to the end of the discount and a button. Pick Plain for the usual banner.</p>
            </fieldset>
            <fieldset class="group" *ngIf="isAdmin()">
              <legend>Banner on Home</legend>
              <p class="muted-card">A <strong>full</strong> banner takes a row of its own. Two <strong>half</strong> banners next to each other share a row. Lower numbers show first.</p>
              <label>Width<select name="bannerSize" [(ngModel)]="bannerSize"><option value="full">Full row</option><option value="half">Half row</option></select></label>
              <label>Order<input type="number" name="bannerOrder" [(ngModel)]="bannerOrder" min="-999" max="999" /></label>
            </fieldset>
            <fieldset class="group">
              <legend>Card picture (optional)</legend>
              <p class="muted-card">Pick a size, then upload a picture made to it. The app draws the offer in this shape. JPEG, PNG or WebP, up to 2 MB.</p>
              <app-size-picker [value]="pictureShape" (valueChange)="pictureShape = $event"></app-size-picker>
              <p class="muted-card">Make the picture <strong>{{ shapeHint(pictureShape) }}</strong>.</p>
              <app-file-upload label="" [previewUrl]="imageUrl() && !cardDesign ? img(imageUrl()) : null" [busy]="busy()" (fileSelected)="takeImage($event)" (removed)="imageUrl.set(null)"></app-file-upload>
              <app-offer-card *ngIf="cardDesign" [ratio]="shapeRatio(pictureShape)" [designKey]="cardDesign" [title]="titleEn || null" [imageUrl]="imageUrl() ? img(imageUrl()) : null" [endsAt]="endsAt ? endsAtIso() : null"></app-offer-card>
            </fieldset>
            <fieldset class="group" *ngIf="isAdmin()">
              <legend>Ribbon and animation (optional)</legend>
              <div class="two"><label>Ribbon (up to 20 characters)<input name="ribbon" [(ngModel)]="ribbon" maxlength="20" placeholder="e.g. HOT DEAL" /></label><label>Animation when the offer is opened<select name="animation" [(ngModel)]="animation"><option value="">None</option><option *ngFor="let a of animations" [value]="a.key">{{ a.name }}</option></select></label></div>
            </fieldset>
          </section>

          <section class="step">
            <header><span class="n">4</span><div><h3>Discount</h3><p>Optional. Percent off chosen products, in every size.</p></div></header>
            <div class="two"><label>% off (1 to 90)<input type="number" min="0" max="90" step="1" name="discountPercent" [(ngModel)]="discountPercent" placeholder="e.g. 20" /></label><label>Ends at<input type="datetime-local" name="endsAt" [(ngModel)]="endsAt" [min]="earliest()" [max]="latest()" /></label></div>
            <label class="check" *ngIf="discountPercent"><input type="checkbox" name="showCountdown" [(ngModel)]="showCountdown" /> Show a sale countdown in the app (counts down to the end time on Home and the offer page)</label>
            <fieldset class="group">
              <legend>Products on discount</legend>
              <div class="find"><input type="search" name="productSearch" [(ngModel)]="productSearch" placeholder="Type a product name to search" (ngModelChange)="searchLater()" (keyup.enter)="searchProducts()" (focus)="firstProducts()" /><button type="button" class="act" [disabled]="busy()" (click)="searchProducts()">Search</button></div>
              <div class="pick-list tall" *ngIf="productResults().length || searched()">
                <div class="pick" *ngFor="let p of productResults(); trackBy: trackId"><span class="grow">{{ p.name }}<small>{{ rupees(p.price * 100) }}</small></span><button type="button" class="chip" *ngIf="!pickedProducts().has(p.id)" (click)="addProduct(p)">+ Add</button><span class="added" *ngIf="pickedProducts().has(p.id)">Added ✓</span></div>
                <p class="muted-card" *ngIf="!productResults().length">No product matches.</p>
              </div>
              <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
              <p class="warn" *ngIf="pickedProducts().size && !discountPercent">Enter the % off above, or these products are left out of the offer.</p>
              <p class="muted-card"><strong>{{ pickedProducts().size }} chosen</strong><span *ngIf="!pickedProducts().size"> (none yet)</span></p>
              <div class="chips"><span class="chip on" *ngFor="let p of pickedProductList(); trackBy: trackId">{{ p.name }} <button type="button" class="x" aria-label="Remove" (click)="removeProduct(p.id)">×</button></span></div>
            </fieldset>
            <p class="muted-card">The discount is on from the start time until the end time. Where two offers cover a product, the bigger discount is used (they do not add up).</p>
          </section>

          <section class="step">
            <header><span class="n">5</span><div><h3>When and where it shows</h3><p>Start time and the pop-ups.</p></div></header>
            <label>Send at (leave empty to send now)<input type="datetime-local" name="startsAt" [(ngModel)]="startsAt" [min]="earliest()" [max]="latest()" /></label>
            <label class="check"><input type="checkbox" name="showOnLoad" [(ngModel)]="showOnLoad" /> Also show this offer as a pop-up when customers open the app<span *ngIf="fee() && fee()!.loadPaise > 0"> (extra {{ rupees(fee()!.loadPaise) }})</span></label>
            <label class="check" *ngIf="isAdmin()"><input type="checkbox" name="showOnWelcome" [(ngModel)]="showOnWelcome" /> Show on the welcome screen when the app opens (once a day; needs a discount or a picture)</label>
            <app-animation-field *ngIf="isAdmin() && showOnWelcome" label="Welcome animation or picture (optional)" hint="Lottie (.json, .lottie), GIF, WebP, PNG, JPEG or MP4. Tall: 1080 × 1920. Leave the bottom quarter clear for the words and button." shape="9 / 16" [tall]="true" [(url)]="welcomeAnimationUrl" [(color)]="welcomeAnimationColor"></app-animation-field>
          </section>

        </form>
          <app-phone-preview [offer]="previewOffer()"></app-phone-preview>
        </div>
        <div panelActions class="foot">
          <div class="foot-text">
            <p class="muted-card" *ngIf="totalFee() > 0">Publishing fee: <strong>{{ rupees(totalFee()) }}</strong>. You pay online first, then the offer goes live at its start time. Cancel before it is sent and the fee is refunded.</p>
            <p class="error" *ngIf="totalFee() > 0 && !fee()!.paymentsAvailable">Online payment is not available right now, so offers with a fee cannot be published yet.</p>
            <p *ngIf="notice()" class="notice">{{ notice() }}</p>
          </div>
          <button class="primary" type="submit" form="offerForm" [disabled]="busy() || f.invalid || !!outsideFestival() || (totalFee() > 0 && !fee()!.paymentsAvailable)">{{ busy() ? 'Saving…' : (totalFee() > 0 ? 'Create and pay ' + rupees(totalFee()) : 'Create offer') }}</button>
        </div>
      </app-side-panel>
      <app-side-panel [wide]="true" [open]="feesOpen()" title="Offer fees" (closed)="feesOpen.set(false)">
        <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
        <p class="notice" role="status" *ngIf="notice()">{{ notice() }}</p>
        <section class="card" *ngIf="isAdmin() && fees()">
          <h3>Offer fees</h3>
          <p class="muted-card">What a store pays to publish an offer (0 is free). A store with its own fee pays that; every other store pays the default. Offers from the business (you) are always free.</p>
          <div class="fee-row"><strong>Default for every store</strong><input type="number" min="0" step="1" name="feeDefault" [(ngModel)]="defaultRupees" /><span>₹</span><button type="button" class="act" [disabled]="busy()" (click)="saveDefault()">Save</button></div>
          <div class="fee-row"><strong>Extra fee to also show an offer when the app opens</strong><input type="number" min="0" step="1" name="feeLoad" [(ngModel)]="loadRupees" /><span>₹</span><button type="button" class="act" [disabled]="busy()" (click)="saveLoad()">Save</button></div>
          <button type="button" class="fee-toggle" [attr.aria-expanded]="showStoreFees()" (click)="showStoreFees.set(!showStoreFees())">
            <span>Store fees <small>{{ ownFeeCount() }} of {{ fees()!.stores.length }} stores have their own fee</small></span><span>{{ showStoreFees() ? 'Hide ▲' : 'Show ▼' }}</span>
          </button>
          <ng-container *ngIf="showStoreFees()">
            <div class="fee-filters">
              <input type="search" name="feeSearch" placeholder="Search a store" [ngModel]="feeSearch()" (ngModelChange)="feeSearch.set($event)" />
              <select name="feeFilter" [ngModel]="feeFilter()" (ngModelChange)="feeFilter.set($event)"><option value="all">All stores</option><option value="own">With own fee</option><option value="default">Paying the default</option></select>
              <small>{{ shownFeeStores().length }} shown</small>
            </div>
            <div class="fee-list">
              <div class="fee-row" *ngFor="let s of shownFeeStores(); let i = index; trackBy: trackFee"><span class="no">{{ i + 1 }}</span><span class="store">{{ s.name }}<small>{{ s.overridePaise === null ? 'default' : 'own fee' }}</small></span><input type="number" min="0" step="1" [name]="'fee-' + s.storeId" [ngModel]="storeRupees()[s.storeId]" (ngModelChange)="setStoreRupees(s.storeId, $event)" [placeholder]="'default ' + (fees()!.defaultPaise / 100)" /><span>₹</span><button type="button" class="act" [disabled]="busy()" (click)="saveStore(s.storeId)">Save</button><button type="button" class="act ghost" *ngIf="s.overridePaise !== null" [disabled]="busy()" (click)="clearStore(s.storeId)">Use default</button></div>
              <p class="muted-card" *ngIf="!shownFeeStores().length">No store matches.</p>
            </div>
          </ng-container>
        </section>
      </app-side-panel>
    </section>
  `,
  styles: [`
    :host{display:flex;flex-direction:column}
    .page{flex:1;min-height:0;display:flex!important;flex-direction:column;gap:12px}
    .top{display:flex;justify-content:space-between;align-items:flex-end;gap:12px;flex-wrap:wrap}
    .top-actions{display:flex;gap:10px}
    app-side-panel .with-preview{grid-template-columns:minmax(0,1fr) 320px}
    @media(max-width:900px){app-side-panel .with-preview{grid-template-columns:1fr}}

    app-data-table small{display:block;font-size:11px;color:var(--muted);margin-top:2px}
    .edit-card{display:grid!important;gap:12px}

    .with-preview{display:grid;grid-template-columns:minmax(0,1fr) 320px;gap:16px;align-items:start}
    .with-preview>app-phone-preview{position:sticky;top:0}
    @media(max-width:1100px){.with-preview{grid-template-columns:1fr}.with-preview>app-phone-preview{position:static}}

    :host{display:block;font-family:'Plus Jakarta Sans',sans-serif;color:var(--ink)}
    h2{font-family:'Bricolage Grotesque',sans-serif;font-size:28px;letter-spacing:-1px;margin:0 0 4px;color:var(--ink)}
    h3{margin:0 0 8px;color:var(--on-card,#141118);font-size:16px}
    .muted{color:var(--muted);font-size:12px;margin:0 0 20px}
    .page{max-width:1280px}
    .card{background:var(--card-bg,#F5F5F7);border-radius:24px;padding:20px;display:grid;gap:12px;margin-bottom:24px;color:var(--on-card,#141118)}
    label{display:grid;gap:4px;font-size:12px;font-weight:700;color:var(--on-card-muted,#5E5A66)}
    input,textarea{border:1px solid rgba(20,17,24,.2);border-radius:12px;padding:10px 12px;font:inherit;background:#fff;color:#141118}
    .primary{justify-self:start;border:0;border-radius:999px;background:#FFD400;color:#141118;padding:10px 20px;font:800 12px 'Plus Jakarta Sans',sans-serif;cursor:pointer}
    .primary:disabled{opacity:.5;cursor:default}
    .error{color:#B00060;margin:0;font-weight:700}
    .notice{color:#04782F;margin:0;font-weight:700}
    .table{background:var(--card-bg,#F5F5F7);border-radius:24px;overflow:auto}
    .row{display:grid;grid-template-columns:2.2fr 1.4fr 1.1fr .9fr .9fr .8fr;gap:12px;padding:14px 18px;border-top:1px solid rgba(20,17,24,.12);min-width:900px;font-size:12px;color:var(--on-card-muted,#5E5A66);align-items:center}
    .row strong{display:block;color:var(--on-card,#141118)}
    .row small{display:block;margin-top:2px}
    .head{border-top:0;font-size:10px;font-weight:700;text-transform:uppercase}
    .badge{justify-self:start;padding:3px 10px;border-radius:999px;font-size:10px;font-weight:800;background:#ECECF0;color:#141118}
    .badge-sent{background:#02F34C}
    .badge-scheduled{background:#FFD400}
    .colour-row{display:flex;gap:10px;align-items:center;flex-wrap:wrap}
    .colour-row label{display:flex;gap:8px;align-items:center;font-weight:700}
    .badge-cancelled{background:#C42F1D}
    .badge-awaitingpayment{background:#FFB020}
    .act.pay{background:#02F34C;color:#141118}
    .act.ghost{background:transparent;color:#141118;border:1px solid rgba(20,17,24,.35)}
    .fee-row{display:flex;gap:10px;align-items:center;font-size:13px;color:var(--on-card,#141118)}
    .fee-row>strong,.fee-row>span:first-child{flex:1}
    .fee-row input{width:110px}
    .fee-toggle{display:flex;justify-content:space-between;align-items:center;gap:12px;width:100%;border:1px solid var(--line);border-radius:14px;background:var(--card);padding:11px 14px;font:800 13px 'Plus Jakarta Sans',sans-serif;color:var(--ink);cursor:pointer;text-align:left}
    .fee-toggle small,.fee-list .store small{display:block;font-size:11px;font-weight:600;color:var(--muted)}
    .fee-filters{display:flex;gap:8px;flex-wrap:wrap;align-items:center}
    .fee-filters input{min-width:220px}
    .fee-list{max-height:300px;overflow-y:auto;border:1px solid var(--line);border-radius:14px;padding:0 12px}
    .fee-list .fee-row{padding:8px 0;border-top:1px solid var(--line)}
    .fee-list .fee-row:first-child{border-top:0}
    .fee-list .no{flex:0 0 28px;color:var(--muted);font-size:11px;text-align:right}
    .fee-list .store{flex:1}
    .act{border:0;border-radius:999px;padding:6px 12px;font:800 11px 'Plus Jakarta Sans',sans-serif;cursor:pointer;background:#EEEAFF;color:#141118}
    .act:disabled{opacity:.5;cursor:default}
    .stores{border:1px solid rgba(20,17,24,.2);border-radius:12px;padding:10px 14px;display:grid;gap:6px;max-height:180px;overflow:auto}
    .stores legend{font-size:12px;font-weight:700;padding:0 6px}
    .check{display:flex;gap:8px;align-items:center;font-size:13px;font-weight:600;color:var(--on-card,#141118)}
    .muted-card{margin:0;font-size:12px;color:var(--on-card-muted,#5E5A66)}
    .banner{max-width:360px;border-radius:12px}
    .designs{max-height:none;overflow:visible}
    .fee-row input[type=datetime-local]{min-width:230px}
    .design-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(120px,1fr));gap:8px}
    .design-tile{display:flex;align-items:center;gap:8px;border:2px solid rgba(20,17,24,.2);border-radius:12px;padding:8px 10px;background:#fff;color:#141118;font:700 12px Inter,sans-serif;cursor:pointer;min-height:44px}
    .design-tile.on{border-color:#141118;box-shadow:0 0 0 2px #FFD400}
    .swatch{width:18px;height:18px;border-radius:50%;flex:none;border:1px solid rgba(20,17,24,.25)}
    .swatch.plain{background:repeating-linear-gradient(45deg,#fff,#fff 3px,#E9E4FF 3px,#E9E4FF 6px)}
    .thumb{width:56px;height:40px;object-fit:cover;border-radius:10px;display:block;flex:none}
    .thumb.blank{display:grid;place-items:center;background:#FFF4D6;color:#141118;font-weight:800;font-size:15px}
    .offer-cell{display:flex;gap:10px;align-items:flex-start;text-align:left}
    .what{min-width:0;flex:1}
    .what strong{display:block;font-size:13px}
    app-data-table .what small.line{display:-webkit-box;-webkit-line-clamp:1;-webkit-box-orient:vertical;overflow:hidden}
    .tags{display:flex;flex-wrap:wrap;gap:4px;margin-top:5px}
    .tags:empty{display:none}
    .tag{border-radius:999px;padding:2px 8px;font-size:10px;font-weight:700;background:#ECECF0;color:#141118;white-space:nowrap}
    .tag.deal{background:#FFF0A8}
    .tag.live{background:#CFF5DB;color:#0B5C2E}
    .tag.quiet{background:transparent;border:1px solid rgba(20,17,24,.2)}
    .banner-line{margin:0}
    .chips{display:flex;flex-wrap:wrap;gap:6px}
    .chip{border:1px solid rgba(20,17,24,.25);border-radius:999px;padding:4px 10px;font:700 11px 'Plus Jakarta Sans',sans-serif;background:#fff;color:#141118;cursor:pointer}
    .chip.on{background:#FFD400;cursor:default}
    .chip .x{border:0;background:transparent;font-weight:900;cursor:pointer}

    .offer-form{display:grid;gap:14px;min-width:0}
    .step{border:1px solid var(--line);border-radius:18px;background:var(--card);padding:16px;display:grid;gap:12px;min-width:0}
    .step>header{display:flex;gap:12px;align-items:center}
    .step>header h3{margin:0;font:800 15px 'Plus Jakarta Sans',sans-serif;color:var(--ink)}
    .step>header p{margin:2px 0 0;font-size:12px;color:var(--muted)}
    .step .n{flex:none;width:28px;height:28px;border-radius:50%;background:#FFD400;color:#141118;display:grid;place-items:center;font:800 13px 'Plus Jakarta Sans',sans-serif}
    .step label{color:var(--ink)}
    .step select{border:1px solid rgba(20,17,24,.2);border-radius:12px;padding:10px 12px;font:inherit;background:#fff;color:#141118;min-width:0}
    .step input[type=checkbox]{width:18px;height:18px;padding:0;flex:none}
    .group{border:1px solid rgba(20,17,24,.15);border-radius:14px;background:#fff;padding:12px 14px;display:grid;gap:10px;min-width:0;margin:0}
    .group legend{font-size:12px;font-weight:800;padding:0 6px;color:var(--ink)}
    .storelist{display:grid;grid-template-columns:repeat(auto-fill,minmax(180px,1fr));gap:6px 14px;max-height:190px;overflow:auto}
    .two{display:grid;grid-template-columns:repeat(auto-fit,minmax(200px,1fr));gap:12px}
    .find{display:flex;gap:8px}.find input{flex:1;min-width:0}
    .more{border:1px dashed var(--line);border-radius:12px;padding:8px 12px;display:grid;gap:10px}
    .more>summary{cursor:pointer;font-weight:800;font-size:12px;color:var(--ink)}
    .more[open]>summary{margin-bottom:8px}
    .foot{display:flex;align-items:center;gap:14px;width:100%;justify-content:flex-end}
    .foot-text{flex:1;min-width:0}
    .foot-text p{margin:0}
    .step .muted-card{color:var(--muted)}
    .pick-list{border:1px solid var(--line);border-radius:12px;max-height:230px;overflow:auto;background:#fff}
    .pick-list.tall{max-height:300px}
    .pick{display:flex;align-items:center;gap:10px;padding:9px 12px;border-top:1px solid var(--line);font-size:13px;font-weight:600;color:var(--ink);cursor:pointer}
    .pick:first-child{border-top:0}
    .pick .grow{flex:1;display:block}
    .pick small{display:block;font-size:11px;color:var(--muted);font-weight:600}
    .pick input[type=checkbox]{margin:0}
    .warn{margin:0;font-size:12px;font-weight:700;color:#8A4B00}
    .added{font-size:11px;font-weight:800;color:#0B7A3E}
    .pick-list .muted-card{padding:10px 12px}
  `],
})
export class CampaignsComponent implements OnInit {
  private api = inject(ApiService);
  private auth = inject(AuthService);
  private config = inject(ConfigService);

  readonly campaigns = signal<Campaign[]>([]);
  readonly columns: DataColumn[] = [{ key: 'offer', label: 'Offer', width: '40%' }, { key: 'when', label: 'Send at' }, { key: 'status', label: 'Status' }, { key: 'sent', label: 'Sent to' }, { key: 'action', label: 'Action' }];
  readonly page = signal(1);
  /** The new or edit form is open. */
  readonly creating = signal(false);
  readonly feesOpen = signal(false);
  readonly filters = filterState('campaigns');
  private readonly found = computed(() => facets(this.campaigns(), this.filters.selected(), { status: c => c.status }));
  readonly shown = computed(() => this.found().shown);
  readonly groups = computed<FilterGroup[]>(() => {
    const found = this.found(), all = this.campaigns();
    const group = (key: string, label: string, of: (row: any) => string, name: (value: string) => string = v => v): FilterGroup =>
      ({ key, label, options: [...new Set(all.map(of))].sort().map(value => ({ value, label: name(value), count: found.count(key, value) })) });
    return [group('status', 'Status', c => c.status, v => (v === 'AwaitingPayment' ? 'Awaiting payment' : v))];
  });
  onFilters(next: Selection) { this.filters.set(next); this.page.set(1); }
  clearFilters() { this.filters.clear(); this.page.set(1); }
  readonly pageSize = signal<number>(DEFAULT_PAGE_SIZE);
  /** The page asked for, or the last one there is after the list shrinks. */
  readonly shownPage = computed(() => Math.min(this.page(), pageCount(this.shown().length, this.pageSize())));
  readonly pageRows = computed(() => this.shown().slice((this.shownPage() - 1) * this.pageSize(), this.shownPage() * this.pageSize()));
  readonly loading = signal(false);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly notice = signal<string | null>(null);
  readonly stores = signal<Store[]>([]);
  readonly fee = signal<{ feePaise: number; paymentsAvailable: boolean; loadPaise: number } | null>(null);
  readonly fees = signal<OfferFees | null>(null);
  readonly showStoreFees = signal(false);
  readonly feeSearch = signal('');
  readonly feeFilter = signal('all');
  ownFeeCount() { return this.fees()?.stores.filter(s => s.overridePaise !== null).length ?? 0; }
  shownFeeStores() {
    const text = this.feeSearch().trim().toLowerCase(), wanted = this.feeFilter();
    return (this.fees()?.stores ?? [])
      .filter(s => (wanted === 'all' || (s.overridePaise !== null) === (wanted === 'own')) && (!text || s.name.toLowerCase().includes(text)))
      .sort((a, b) => a.name.localeCompare(b.name));
  }
  trackFee = (_: number, s: { storeId: string }) => s.storeId;
  readonly storeRupees = signal<Record<string, string>>({});
  defaultRupees = '0';
  loadRupees = '0';
  readonly picked = signal<Set<string>>(new Set());

  /** An administrator picks stores; store staff always announce for their own store. */
  isAdmin(): boolean { return this.auth.hasRole(Role.ApplicationAdmin) || this.auth.hasRole(Role.Admin); }

  toggle(id: string) {
    const next = new Set(this.picked());
    if (!next.delete(id)) next.add(id);
    this.picked.set(next);
  }

  rupees(paise: number) { return '₹' + (paise / 100).toFixed(2).replace(/\.00$/, ''); }

  setStoreRupees(id: string, value: string) { this.storeRupees.set({ ...this.storeRupees(), [id]: value }); }

  private loadFees() {
    this.api.get<OfferFees>('/admin/offer-fees').subscribe({
      next: r => this.showFees(r.data),
      error: () => {},
    });
  }

  private showFees(data: OfferFees | undefined) {
    if (!data) return;
    this.fees.set(data);
    this.defaultRupees = String(data.defaultPaise / 100);
    this.loadRupees = String((data.loadPaise ?? 0) / 100);
    this.storeRupees.set(Object.fromEntries(data.stores.map(s => [s.storeId, s.overridePaise === null ? '' : String(s.overridePaise / 100)])));
  }

  private saveFee(path: string, rupees: string | number | null) {
    if (this.busy()) return;
    const paise = rupees === null || rupees === '' ? null : Math.round(Number(rupees) * 100);
    if (paise !== null && (Number.isNaN(paise) || paise < 0)) { this.error.set('Give the fee as a number of rupees, 0 or more.'); return; }
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    this.api.put<OfferFees>(path, { amountPaise: paise }).subscribe({
      next: r => { this.busy.set(false); this.notice.set('Fee saved.'); this.showFees(r.data); },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not save the fee.'); },
    });
  }

  saveDefault() { this.saveFee('/admin/offer-fees/default', this.defaultRupees); }
  saveLoad() { this.saveFee('/admin/offer-fees/load', this.loadRupees); }
  saveStore(id: string) { this.saveFee('/admin/offer-fees/stores/' + id, this.storeRupees()[id] ?? ''); }
  clearStore(id: string) { this.saveFee('/admin/offer-fees/stores/' + id, null); }

  /** Starts paying the fee of an offer: asks the server what to open, then opens the provider's checkout. Card and UPI details never reach us. */
  pay(c: Campaign) {
    if (this.busy()) return;
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    this.api.post<StartPayment>('/admin/campaigns/' + c.id + '/payment').subscribe({
      next: r => { this.busy.set(false); if (r.data) this.openCheckout(c, r.data); },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not start the payment.'); this.load(); },
    });
  }

  private openCheckout(c: Campaign, start: StartPayment) {
    const open = () => {
      const checkout = new Razorpay({
        key: start.keyId,
        amount: start.amountPaise,
        currency: start.currency,
        name: 'QuickCart',
        description: start.orderNumber,
        order_id: start.providerOrderId,
        handler: (response: any) => this.confirmPayment(c, response),
        modal: { ondismiss: () => this.load() },
      });
      checkout.open();
    };
    if (typeof Razorpay !== 'undefined') { open(); return; }
    const script = document.createElement('script');
    script.src = 'https://checkout.razorpay.com/v1/checkout.js';
    script.onload = open;
    script.onerror = () => this.error.set('Could not load the payment screen. Check your connection and try again.');
    document.head.appendChild(script);
  }

  private confirmPayment(c: Campaign, response: any) {
    this.busy.set(true);
    this.api.post<Campaign>('/admin/campaigns/' + c.id + '/payment/confirm', {
      providerOrderId: response.razorpay_order_id,
      providerPaymentId: response.razorpay_payment_id,
      signature: response.razorpay_signature,
    }).subscribe({
      next: () => { this.busy.set(false); this.notice.set('Fee paid. The offer will be sent at its start time.'); this.load(); },
      // The money is not lost: the server also finds the payment on its own within a few minutes.
      error: e => { this.busy.set(false); this.error.set((e?.message ?? 'We could not confirm the payment yet.') + ' If you were charged, it will be confirmed shortly.'); this.load(); },
    });
  }

  storeNames(c: Campaign) { return c.stores.map(s => s.name).join(', '); }
  /** The first two stores and how many more, so a long list does not stretch the row. */
  shortStores(c: Campaign) {
    if (c.allStores) return 'All stores';
    const more = c.stores.length - 2;
    return c.stores.slice(0, 2).map(s => s.name).join(', ') + (more > 0 ? ` +${more} more` : '');
  }

  /** Store staff can cancel only offers that are for their store alone; an administrator can cancel any. */
  canCancel(c: Campaign) { return this.isAdmin() || c.stores.length === 1; }

  notify = true;
  showOnLoad = false;
  showOnWelcome = false;
  welcomeAnimationUrl: string | null = null;
  welcomeAnimationColor: string | null = null;
  discountPercent: number | null = null;
  endsAt = '';
  productSearch = '';
  uploadFile: File | null = null;
  readonly imageUrl = signal<string | null>(null);
  readonly productResults = signal<ProductChoice[]>([]);
  readonly pickedProducts = signal<Map<string, string>>(new Map());

  img(url: string | null | undefined): string { return url && url.startsWith('/') ? this.config.getBaseUrl().replace(/\/api\/?$/, '') + url : (url ?? ''); }

  /** What the person asking would pay: the normal fee, plus the app-open fee when they ask for the pop-up (store staff only; the server decides). */
  totalFee(): number {
    const mine = this.fee();
    return mine ? mine.feePaise + (this.showOnLoad && mine.feePaise >= 0 && !this.isAdmin() ? mine.loadPaise : 0) : 0;
  }

  private lastPreview: { key: string; value: any } = { key: '', value: null };
  /** The preview is handed the same object until something it shows changes, so it is not rebuilt on every screen check. */
  previewOffer() {
    const value = { titleEn: this.titleEn, titleMr: this.titleMr, bodyEn: this.bodyEn, bodyMr: this.bodyMr, discountPercent: +(this.discountPercent || 0), design: this.festival()?.motif ?? this.cardDesign, imageUrl: this.imageUrl() ? this.img(this.imageUrl()) : null, endsAt: this.endsAt && !Number.isNaN(new Date(this.endsAt).getTime()) ? this.endsAtIso() : null, popup: this.showOnLoad, ribbon: this.ribbon, animation: this.animation, shape: this.pictureShape };
    const key = JSON.stringify(value);
    if (key !== this.lastPreview.key) this.lastPreview = { key, value };
    return this.lastPreview.value;
  }
  readonly storeSearch = signal('');
  readonly searched = signal(false);
  trackId = (_: number, p: { id: string }) => p.id;
  emptySet() { return new Set<string>(); }
  readonly shownStores = computed(() => {
    const text = this.storeSearch().trim().toLowerCase();
    return this.stores().filter(s => !text || s.name.toLowerCase().includes(text)).sort((x, y) => x.name.localeCompare(y.name));
  });
  private readonly pickedStoresList = computed(() => this.stores().filter(s => this.picked().has(s.id)));
  pickedStoreList() { return this.pickedStoresList(); }
  pickShownStores() { const next = new Set(this.picked()); this.shownStores().forEach(s => next.add(s.id)); this.picked.set(next); }
  private searchTimer?: ReturnType<typeof setTimeout>;
  /** Searches a moment after the person stops typing. */
  searchLater() { clearTimeout(this.searchTimer); this.searchTimer = setTimeout(() => this.searchProducts(), 350); }
  /** The first time the box is used, some products are shown so there is something to choose from. */
  firstProducts() { if (!this.searched() && !this.productResults().length) this.searchProducts(); }

  /** Kept until the choice changes: a new list on every screen check would redraw the chips, which asks for another check, without end. */
  private readonly pickedList = computed(() => [...this.pickedProducts()].map(([id, name]) => ({ id, name })));
  pickedProductList() { return this.pickedList(); }

  searchProducts() {
    this.api.get<ProductChoice[]>('/admin/campaigns/products?search=' + encodeURIComponent(this.productSearch.trim())).subscribe({
      next: r => { this.productResults.set(r.data ?? []); this.searched.set(true); },
      error: e => this.error.set(e?.message ?? 'Could not search products.'),
    });
  }

  addProduct(p: ProductChoice) { this.pickedProducts.set(new Map(this.pickedProducts()).set(p.id, p.name)); }

  removeProduct(id: string) {
    const next = new Map(this.pickedProducts());
    next.delete(id);
    this.pickedProducts.set(next);
  }

  /** The upload card hands over a checked picture, which is sent at once. */
  takeImage(file: File) { this.uploadFile = file; this.uploadImage(); }

  pickImage(event: Event) { this.uploadFile = (event.target as HTMLInputElement).files?.[0] ?? null; }

  uploadImage() {
    if (!this.uploadFile || this.busy()) return;
    const data = new FormData();
    data.append('file', this.uploadFile);
    this.busy.set(true); this.error.set(null);
    this.api.post<{ imageUrl: string }>('/admin/campaigns/image', data).subscribe({
      next: r => { this.busy.set(false); this.imageUrl.set(r.data?.imageUrl ?? null); this.uploadFile = null; this.notice.set('Picture uploaded.'); },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not upload the picture.'); },
    });
  }

  productNames(c: Campaign) { return c.products.map(p => p.name).join(', '); }

  /** A discount that is on right now can be ended early. */
  isRunning(c: Campaign) { return c.discountPercent > 0 && c.status !== 'Cancelled' && !!c.endsAt && new Date(c.endsAt) > new Date() && new Date(c.startsAt) <= new Date(); }

  endDiscount(c: Campaign) {
    if (this.busy()) return;
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    this.api.post<Campaign>('/admin/campaigns/' + c.id + '/end-discount').subscribe({
      next: () => { this.busy.set(false); this.notice.set('Discount ended.'); this.load(); },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not end the discount.'); this.load(); },
    });
  }

  /** Dates can change while the offer waits to be sent, or (its end only) while a discount is still on. Not for a cancelled one. */
  canReschedule(c: Campaign) {
    if (c.status === 'Cancelled' || !this.canCancel(c)) return false;
    return c.status === 'Scheduled' || c.status === 'AwaitingPayment' || (c.discountPercent > 0 && !!c.endsAt && new Date(c.endsAt) > new Date());
  }

  readonly scheduling = signal<Campaign | null>(null);
  schedStart = '';
  schedEnd = '';

  private local(iso: string | null | undefined): string {
    if (!iso) return '';
    const d = new Date(iso);
    const p = (n: number) => String(n).padStart(2, '0');
    return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`;
  }

  startSchedule(c: Campaign) {
    this.error.set(null);
    this.notice.set(null);
    this.schedStart = this.local(c.startsAt);
    this.schedEnd = this.local(c.endsAt);
    this.scheduling.set(c);
  }

  saveSchedule() {
    const c = this.scheduling();
    if (!c || this.busy()) return;
    const sent = c.status === 'Sent';
    if (!sent && !this.schedStart) { this.error.set('Choose when the offer starts.'); return; }
    if (c.discountPercent > 0 && !this.schedEnd) { this.error.set('Choose when the discount ends.'); return; }
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    const body = {
      startsAt: sent || !this.schedStart ? null : new Date(this.schedStart).toISOString(),
      endsAt: c.discountPercent > 0 && this.schedEnd ? new Date(this.schedEnd).toISOString() : null,
    };
    this.api.put<Campaign>('/admin/campaigns/' + c.id + '/schedule', body).subscribe({
      next: () => { this.busy.set(false); this.scheduling.set(null); this.notice.set('Schedule changed.'); this.load(); },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not change the schedule.'); },
    });
  }

  /** The offer whose card is being changed (administrators only), with the design and picture choice for it. */
  readonly editing = signal<Campaign | null>(null);
  editDesign = '';
  editShape = '';
  editBannerSize: 'full' | 'half' = 'full';
  editBannerOrder = 0;
  editCountdown = false;
  editKeepPicture = true;
  editRibbon = '';
  editAnimation = '';
  editCardUrl: string | null = null;
  editCardColor: string | null = null;

  private lastEditPreview: { key: string; value: any } = { key: '', value: null };
  /** The same object until something shown changes, like previewOffer(). */
  editPreview(c: Campaign) {
    const value = { titleEn: c.titleEn, titleMr: c.titleMr ?? '', bodyEn: c.bodyEn ?? '', bodyMr: c.bodyMr ?? '', discountPercent: c.discountPercent, design: this.editDesign, imageUrl: this.editKeepPicture && c.imageUrl ? this.img(c.imageUrl) : null, endsAt: c.endsAt || null, popup: c.showOnLoad, ribbon: this.editRibbon, animation: this.editAnimation, shape: this.editShape };
    const key = JSON.stringify(value);
    if (key !== this.lastEditPreview.key) this.lastEditPreview = { key, value };
    return this.lastEditPreview.value;
  }

  startEdit(c: Campaign) {
    this.error.set(null);
    this.notice.set(null);
    this.editing.set(c);
    this.editDesign = c.cardDesign ?? '';
    this.editShape = c.pictureShape ?? '';
    this.editBannerSize = c.bannerSize ?? 'full';
    this.editBannerOrder = c.bannerOrder ?? 0;
    this.editCountdown = !!c.showCountdown;
    this.editKeepPicture = true;
    this.editRibbon = c.ribbon ?? '';
    this.editAnimation = c.animation ?? '';
    this.editCardUrl = c.cardAnimationUrl ?? null;
    this.editCardColor = c.cardAnimationColor ?? null;
  }

  saveCard() {
    const c = this.editing();
    if (!c || this.busy()) return;
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    const body = { cardDesign: this.editDesign || null, imageUrl: this.editKeepPicture ? (c.imageUrl ?? null) : null, ribbon: this.editRibbon.trim() || null, animation: this.editAnimation || null, cardAnimationUrl: this.editCardUrl ?? '', cardAnimationColor: this.editCardColor, pictureShape: this.editShape, bannerSize: this.editBannerSize, bannerOrder: Number(this.editBannerOrder) || 0, showCountdown: this.editCountdown };
    this.api.put<Campaign>('/admin/campaigns/' + c.id + '/card', body).subscribe({
      next: () => { this.busy.set(false); this.editing.set(null); this.notice.set('Card changed.'); this.load(); },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not change the card.'); },
    });
  }

  /** Published festivals whose theme this person may use now; the server gives none to staff who may not. */
  readonly festivals = signal<FestivalChoice[]>([]);
  readonly festivalId = signal('');
  readonly festival = computed(() => this.festivals().find(f => f.id === this.festivalId()) ?? null);

  earliest(): string { const f = this.festival(); return f ? f.startDate + 'T00:00' : ''; }
  latest(): string { const f = this.festival(); return f ? f.endDate + 'T23:59' : ''; }

  /** Picking a festival fills the discount's end with its last day and drops dates and a card design that no longer fit. */
  chooseFestival(id: string) {
    this.festivalId.set(id);
    if (!this.festival()) return;
    this.cardDesign = '';
    this.endsAt = this.latest();
    if (this.startsAt && (this.startsAt < this.earliest() || this.startsAt > this.latest())) this.startsAt = '';
  }

  /** Why the typed dates do not fit the chosen festival, or null. */
  outsideFestival(): string | null {
    const f = this.festival();
    if (!f) return null;
    const outside = (value: string) => !!value && (value < this.earliest() || value > this.latest());
    return outside(this.startsAt) || (!!this.discountPercent && outside(this.endsAt)) ? `Dates must be inside ${f.nameEnglish}.` : null;
  }

  titleEn = '';
  /** The festival card design key, or empty for the plain banner. Only administrators see the choice. */
  cardDesign = '';
  /** The chosen picture size; empty is the default banner. */
  pictureShape = '';
  bannerSize: 'full' | 'half' = 'full';
  bannerOrder = 0;
  showCountdown = false;
  shapeRatio(key: string) { return sizeOf(key).ratio; }
  shapeHint(key: string) { return sizeHint(key); }
  ribbon = '';
  animation = '';
  readonly animations = CARD_ANIMATIONS;
  animationLabel(key: string) { return animationName(key) || key; }
  readonly designs = OFFER_CARD_DESIGNS;
  designName(key: string | null | undefined): string { return designOf(key)?.name ?? ''; }
  /** The picked end time (a local date and time) as the ISO text the card's countdown reads. */
  endsAtIso(): string { return new Date(this.endsAt).toISOString(); }
  bodyEn = '';
  titleMr = '';
  bodyMr = '';
  startsAt = '';

  ngOnInit() {
    this.loading.set(true);
    this.load();
    this.api.get<FestivalChoice[]>('/festivals').subscribe({ next: r => this.festivals.set(r.data ?? []), error: () => {} });
    this.api.get<{ feePaise: number; paymentsAvailable: boolean; loadPaise: number }>('/admin/offer-fees/mine').subscribe({ next: r => this.fee.set(r.data ?? null), error: () => {} });
    if (this.isAdmin()) {
      this.loadFees();
      this.api.get<Store[]>('/stores').subscribe({ next: r => this.stores.set((r.data ?? []).filter(s => s.isActive)), error: () => {} });
    }
  }

  load() {
    this.api.get<Campaign[]>('/admin/campaigns').subscribe({
      next: r => {
        this.campaigns.set(r.data ?? []);
        this.loading.set(false);
      },
      error: e => {
        this.error.set(e?.message ?? 'Could not load offers.');
        this.loading.set(false);
      },
    });
  }

  create() {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);
    const body = {
      titleEn: this.titleEn.trim(),
      bodyEn: this.bodyEn.trim() || null,
      notify: this.notify,
      showOnLoad: this.showOnLoad,
      showOnWelcome: this.isAdmin() && this.showOnWelcome,
      welcomeAnimationUrl: this.isAdmin() && this.showOnWelcome ? this.welcomeAnimationUrl : null,
      welcomeAnimationColor: this.isAdmin() && this.showOnWelcome ? this.welcomeAnimationColor : null,
      imageUrl: this.imageUrl(),
      pictureShape: this.pictureShape || null,
      bannerSize: this.isAdmin() ? this.bannerSize : 'full',
      bannerOrder: this.isAdmin() ? Number(this.bannerOrder) || 0 : 0,
      showCountdown: !!this.discountPercent && this.showCountdown,
      cardDesign: this.isAdmin() && this.cardDesign && !this.festivalId() ? this.cardDesign : null,
      festivalId: this.festivalId() || null,
      ribbon: this.isAdmin() ? this.ribbon.trim() || null : null,
      animation: this.isAdmin() ? this.animation || null : null,
      discountPercent: this.discountPercent ?? 0,
      endsAt: this.discountPercent && this.endsAt ? new Date(this.endsAt).toISOString() : null,
      productIds: this.discountPercent ? [...this.pickedProducts().keys()] : [],
      titleMr: this.titleMr.trim() || null,
      bodyMr: this.bodyMr.trim() || null,
      startsAt: this.startsAt ? new Date(this.startsAt).toISOString() : null,
      storeIds: this.isAdmin() ? [...this.picked()] : [],
    };
    this.api.post<Campaign>('/admin/campaigns', body).subscribe({
      next: created => {
        this.busy.set(false);
        this.creating.set(false);
        const owes = (created.data?.feePaise ?? 0) > 0;
        this.notice.set(owes ? 'Offer created. Pay the fee to publish it.' : this.startsAt ? 'Offer scheduled.' : 'Offer created. It is sent within a minute.');
        if (owes && created.data) setTimeout(() => this.pay(created.data!), 0);
        this.titleEn = this.bodyEn = this.titleMr = this.bodyMr = this.startsAt = this.endsAt = this.productSearch = '';
        this.notify = true; this.showOnLoad = false; this.showOnWelcome = false; this.welcomeAnimationUrl = null; this.welcomeAnimationColor = null; this.discountPercent = null;
        this.imageUrl.set(null); this.productResults.set([]); this.pickedProducts.set(new Map());
        this.cardDesign = ''; this.pictureShape = ''; this.bannerSize = 'full'; this.bannerOrder = 0; this.showCountdown = false; this.ribbon = ''; this.animation = ''; this.festivalId.set('');
        this.picked.set(new Set());
        this.load();
      },
      error: e => {
        this.busy.set(false);
        this.error.set(e?.message ?? 'Could not create the offer.');
      },
    });
  }

  /** Takes the offer out of the app and this list. Asked first, because it cannot be brought back from here. */
  remove(campaign: Campaign) {
    if (this.busy()) return;
    const unsent = campaign.status === 'Scheduled' || campaign.status === 'AwaitingPayment';
    const effect = unsent ? 'It will not be sent, and a fee already paid is refunded.' : 'A notification already sent stays with customers.';
    if (!window.confirm(`Remove "${campaign.titleEn}"? It leaves the customer app and this list, and any discount stops. ${effect}`)) return;
    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);
    this.api.post<Campaign>(`/admin/campaigns/${campaign.id}/remove`).subscribe({
      next: () => { this.busy.set(false); this.notice.set('Offer removed.'); this.load(); },
      error: e => { this.busy.set(false); this.error.set(e?.message ?? 'Could not remove the offer.'); this.load(); },
    });
  }

  cancel(campaign: Campaign) {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);
    this.api.post<Campaign>(`/admin/campaigns/${campaign.id}/cancel`).subscribe({
      next: () => {
        this.busy.set(false);
        this.notice.set('Offer cancelled.');
        this.load();
      },
      error: e => {
        this.busy.set(false);
        this.error.set(e?.message ?? 'Could not cancel the offer.');
        this.load();
      },
    });
  }
}
