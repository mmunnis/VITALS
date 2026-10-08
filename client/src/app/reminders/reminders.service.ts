import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  type AcknowledgeReminderRequest,
  type RecordReminders,
  type Reminder,
  type ReminderLog,
  type ReminderSettings,
  type ReminderSettingsRequest,
  type TestEmailResult,
  apiBase,
} from '../api/types';

/** The longest note an acknowledgement takes. */
export const MAX_ACK_NOTE = 500;

/** The log's filters, as the Reminders log page sends them. */
export interface ReminderLogQuery {
  readonly record?: string;
  readonly person?: string;
  readonly state?: 'delivered' | 'notDelivered' | 'acknowledged' | 'closed' | null;
  readonly days?: number;
  readonly page?: number;
  readonly pageSize?: number;
}

/**
 * Reminders (sub-project 5 spec 3 "5b"): a record's (`GET records/{id}/reminders`), acknowledging one
 * (`POST reminders/acknowledge`), and for Administrators the settings (`GET` and `PUT settings/reminders`), the test
 * email (`POST settings/reminders/test`) and the log (`GET reminders`).
 */
@Injectable({ providedIn: 'root' })
export class RemindersService {
  private readonly http = inject(HttpClient);

  forRecord(recordId: string): Promise<RecordReminders> {
    return firstValueFrom(this.http.get<RecordReminders>(`${apiBase}/records/${encodeURIComponent(recordId)}/reminders`));
  }

  /** Acknowledges a reminder with a note, trimmed: the reminder as it stands after. */
  acknowledge(request: AcknowledgeReminderRequest): Promise<Reminder> {
    return firstValueFrom(this.http.post<Reminder>(`${apiBase}/reminders/acknowledge`, { ...request, note: request.note?.trim() ?? '' }));
  }

  settings(): Promise<ReminderSettings> {
    return firstValueFrom(this.http.get<ReminderSettings>(`${apiBase}/settings/reminders`));
  }

  saveSettings(request: ReminderSettingsRequest): Promise<ReminderSettings> {
    return firstValueFrom(this.http.put<ReminderSettings>(`${apiBase}/settings/reminders`, request));
  }

  /** Sends a test email through the relay on the page, saved or not. */
  testEmail(request: ReminderSettingsRequest): Promise<TestEmailResult> {
    return firstValueFrom(this.http.post<TestEmailResult>(`${apiBase}/settings/reminders/test`, { ...request, expectedVersion: undefined }));
  }

  log(query: ReminderLogQuery): Promise<ReminderLog> {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(query)) {
      if (value !== undefined && value !== null && value !== '') {
        params = params.set(key, String(value).trim());
      }
    }

    return firstValueFrom(this.http.get<ReminderLog>(`${apiBase}/reminders`, { params }));
  }
}
