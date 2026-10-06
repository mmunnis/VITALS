import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase } from '../../api/types';

/** A record's files. Uploads go through UploadQueue, which shows their progress. */
@Injectable({ providedIn: 'root' })
export class AttachmentsService {
  private readonly http = inject(HttpClient);

  /** DELETE attachments/{id}: refused while the record uses the file, or is archived. */
  delete(id: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${apiBase}/attachments/${encodeURIComponent(id)}`));
  }
}
