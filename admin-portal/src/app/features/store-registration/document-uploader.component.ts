import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output, computed, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { StoreDocument, StoreDocumentType } from '../../core/models/store-registration.model';
import { FieldHelpComponent } from '../../shared/components/field-help/field-help.component';
import { DOCUMENTS, DocumentSpec, FILE_ACCEPT, checkFile, formatSize, isRequired } from './store-registration.fields';

export interface DocumentUploadEvent { type: StoreDocumentType; file: File; }

/**
 * One row per document the application needs: what it is (with a help bubble), whether it is required, and a button to choose,
 * replace or remove the file. Files are checked for type and size here for instant feedback; the server checks again.
 */
@Component({
  selector: 'app-document-uploader',
  standalone: true,
  imports: [FieldHelpComponent, DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <ul class="docs">
      @for (spec of specs; track spec.type) {
        <li [class.done]="!!find(spec.type)" [class.todo]="!find(spec.type) && required(spec)">
          <div class="head">
            <span class="name">{{ spec.label }}
              <app-field-help [text]="spec.help" example="PDF, JPG or PNG, up to 5 MB" [label]="spec.label" />
            </span>
            <span class="badge" [class.req]="required(spec)">{{ find(spec.type) ? 'Uploaded' : required(spec) ? 'Required' : 'Optional' }}</span>
          </div>

          @if (find(spec.type); as doc) {
            <div class="file">
              <span class="fname" [title]="doc.fileName">{{ doc.fileName }}</span>
              <span class="meta">{{ size(doc.sizeBytes) }} · {{ doc.uploadedAt | date: 'short' }}</span>
              @if (canDownload) { <button type="button" class="link" (click)="download.emit(doc)">View</button> }
              @if (!locked) {
                <label class="btn small" [class.disabled]="busy">Replace
                  <input type="file" [accept]="accept" [disabled]="busy" (change)="pick($event, spec)" [attr.aria-label]="'Replace ' + spec.label" />
                </label>
                <button type="button" class="link danger" [disabled]="busy" (click)="remove.emit(doc)">Remove</button>
              }
            </div>
          } @else if (!locked) {
            <label class="btn" [class.disabled]="busy">{{ uploading() === spec.type ? 'Uploading…' : 'Choose file' }}
              <input type="file" [accept]="accept" [disabled]="busy" (change)="pick($event, spec)" [attr.aria-label]="'Upload ' + spec.label" />
            </label>
          }
          @if (messages()[spec.type]) { <small class="error" role="alert">{{ messages()[spec.type] }}</small> }
        </li>
      }
    </ul>
  `,
  styles: [`
    :host{display:block;font-family:'Inter',sans-serif;color:#fff}
    .docs{list-style:none;margin:0;padding:0;display:grid;gap:10px}
    li{background:rgba(255,255,255,.1);border-radius:18px;padding:12px 14px;display:grid;gap:8px;border:2px solid transparent}
    li.todo{border-color:rgba(255,212,0,.5)}li.done{border-color:rgba(2,243,76,.5)}
    .head{display:flex;justify-content:space-between;gap:10px;align-items:center}.name{font-size:12px;font-weight:700;display:flex;gap:8px;align-items:center}
    .badge{font-size:10px;font-weight:800;padding:3px 10px;border-radius:999px;background:rgba(255,255,255,.2)}.badge.req{background:#FFD400;color:#141118}
    li.done .badge{background:#02F34C;color:#141118}
    .file{display:flex;gap:10px;align-items:center;flex-wrap:wrap;font-size:12px}.fname{font-weight:700;max-width:220px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.meta{color:#E9E4FF;font-size:11px}
    .btn{display:inline-block;border-radius:999px;background:#FFD400;color:#141118;font:800 11px 'Inter',sans-serif;padding:9px 16px;cursor:pointer;width:fit-content;position:relative;overflow:hidden}
    .btn.small{padding:6px 12px;background:#EAE4FF}.btn.disabled{opacity:.5;cursor:not-allowed}
    .btn input{position:absolute;inset:0;opacity:0;cursor:pointer;font-size:0}.btn:focus-within{outline:3px solid #fff}
    .link{background:none;border:0;color:#FFD400;font:800 11px 'Inter',sans-serif;text-decoration:underline;cursor:pointer;padding:0}.link.danger{color:#FFC6E2}
    .error{color:#FFC6E2;font-size:11px;font-weight:700}
  `],
})
export class DocumentUploaderComponent {
  @Input() documents: StoreDocument[] = [];
  /** Whether a GST number / licence number was entered; they make the matching documents required. */
  @Input() hasGst = false;
  @Input() hasLicense = false;
  @Input() busy = false;
  /** Read-only: no choose/replace/remove (used once an application is submitted). */
  @Input() locked = false;
  @Input() canDownload = false;
  @Input() set uploadingType(value: StoreDocumentType | null) { this.uploading.set(value); }
  /** Server-side error for a document type, shown under its row. */
  @Input() set errors(value: Partial<Record<StoreDocumentType, string>>) { this.serverMessages.set(value ?? {}); }

  @Output() upload = new EventEmitter<DocumentUploadEvent>();
  @Output() remove = new EventEmitter<StoreDocument>();
  @Output() download = new EventEmitter<StoreDocument>();

  readonly specs = DOCUMENTS;
  readonly accept = FILE_ACCEPT;
  readonly uploading = signal<StoreDocumentType | null>(null);
  private readonly serverMessages = signal<Partial<Record<StoreDocumentType, string>>>({});
  private readonly localMessages = signal<Partial<Record<StoreDocumentType, string>>>({});
  readonly messages = computed(() => ({ ...this.serverMessages(), ...this.localMessages() }));

  find(type: StoreDocumentType): StoreDocument | undefined { return this.documents.find(d => d.type === type); }
  required(spec: DocumentSpec): boolean { return isRequired(spec, this.hasGst, this.hasLicense); }
  size(bytes: number): string { return formatSize(bytes); }

  pick(event: Event, spec: DocumentSpec): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = ''; // so choosing the same file again still fires
    if (!file) return;
    const problem = checkFile(file, spec);
    this.localMessages.update(m => ({ ...m, [spec.type]: problem ?? undefined }));
    if (!problem) this.upload.emit({ type: spec.type, file });
  }
}
