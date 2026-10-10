import type { components } from './schema';

/** The API's schemas, generated from its OpenAPI document (npm run generate:api). */
export type Schemas = components['schemas'];

export type MeResponse = Schemas['MeResponse'];
export type LoginRequest = Schemas['LoginRequest'];

/** How people sign in (sub-project 6): Local, Hybrid or SSO only, and what the sign-in page offers. */
export type AuthMode = Schemas['AuthMode'];
export type SignInOptions = Schemas['SignInOptionsResponse'];
export type ProblemDetails = Schemas['ProblemDetails'];

/** Every 409: reload when it carries currentConcurrencyStamp or currentVersion, otherwise keep the user's edits. */
export type ConflictProblem = Schemas['ConflictProblem'];

/** A system or component as the record pages read it: columns, layout, values, components and watched dates. */
export type RecordResponse = Schemas['RecordResponse'];
export type LayoutSection = Schemas['LayoutSectionResponse'];
export type LayoutField = Schemas['LayoutFieldResponse'];
export type ComponentNode = Schemas['ComponentNodeResponse'];
export type ExpiringItem = Schemas['ExpiringItemResponse'];
export type RecordLink = Schemas['RecordLinkResponse'];
export type Attachment = Schemas['AttachmentResponse'];
export type KnowledgeEntry = Schemas['KnowledgeEntryResponse'];
export type AddedReview = Schemas['AddedReviewResponse'];
export type RevealedSecret = Schemas['RevealedSecretResponse'];
export type SystemListItem = Schemas['SystemListItemResponse'];
export type SystemListPage = Schemas['PagedResultOfSystemListItemResponse'];
export type KnowledgeListItem = Schemas['KnowledgeListItemResponse'];
export type KnowledgeListPage = Schemas['PagedResultOfKnowledgeListItemResponse'];
export type LookupList = Schemas['LookupListResponse'];
export type LookupValue = Schemas['LookupValueResponse'];
export type TemplateSummary = Schemas['TemplateSummaryResponse'];
export type TemplateDetails = Schemas['TemplateResponse'];
export type TemplateVersion = Schemas['TemplateVersionResponse'];
export type FieldTypeSummary = Schemas['FieldTypeSummary'];

/** One result of the record picker (`GET records/lookup`): a system or component, and what matched. */
export type RecordLookupItem = Schemas['RecordLookupItemResponse'];

/** Search (`GET search`, `GET search/quick`): a page of hits with the counts per filter value, and quick results. */
export type SearchResponse = Schemas['SearchResponse'];
export type SearchHit = Schemas['SearchHitResponse'];
export type SearchHitKind = Schemas['SearchHitKind'];
export type SearchCount = Schemas['SearchCountResponse'];
export type SearchCounts = Schemas['SearchCountsResponse'];
export type QuickSearchResponse = Schemas['QuickSearchResponse'];
export type QuickHost = Schemas['QuickHostResponse'];

/** The dashboard (`GET dashboard`): four panels, each a page of rows with how many there are in all. */
export type DashboardResponse = Schemas['DashboardResponse'];
export type DashboardRecordSummary = Schemas['DashboardRecordSummary'];
export type DashboardExpiringItem = Schemas['DashboardExpiringItem'];
export type DashboardReviewItem = Schemas['DashboardReviewItem'];
export type DashboardIncompleteItem = Schemas['DashboardIncompleteItem'];
export type DashboardGap = Schemas['DashboardGap'];
export type DashboardRecentItem = Schemas['DashboardRecentItem'];
export type DashboardReminder = Schemas['DashboardReminder'];

/** Reminders (sub-project 5b): a record's, acknowledging one, the settings and the test email, and the log. */
export type RecordReminders = Schemas['RecordRemindersResponse'];
export type Reminder = Schemas['ReminderResponse'];
export type ReminderEvent = Schemas['ReminderEventResponse'];
export type ReminderDelivery = Schemas['ReminderDeliveryResponse'];
export type ReminderPerson = Schemas['ReminderPersonResponse'];
export type ReminderAcknowledgement = Schemas['ReminderAcknowledgementResponse'];
export type AcknowledgeReminderRequest = Schemas['AcknowledgeReminderRequest'];
export type ReminderSettings = Schemas['ReminderSettingsResponse'];
export type ReminderSettingsRequest = Schemas['ReminderSettingsRequest'];
export type ReminderStatus = Schemas['ReminderStatusResponse'];
export type ReminderRun = Schemas['ReminderRunResponse'];
export type TestEmailResult = Schemas['TestEmailResponse'];
export type ReminderPreview = Schemas['ReminderPreviewResponse'];
export type ReminderLog = Schemas['ReminderLogResponse'];
export type ReminderLogEntry = Schemas['ReminderLogEntryResponse'];
export type ReminderLogItem = Schemas['ReminderLogItemResponse'];
export type SmtpSecurity = Schemas['SmtpSecurity'];

/** The organization's name from Settings, for everyone (the sign-in page included). */
export type Organization = Schemas['OrganizationResponse'];

/** Administration (6a): accounts, your own password, the Administrators, settings, lookup usage and the overview. */
export type ChangePasswordRequest = Schemas['ChangePasswordRequest'];
export type Administrator = Schemas['AdministratorResponse'];
export type UserSummary = Schemas['UserSummary'];
export type UserChange = Schemas['UserChange'];
export type UserList = Schemas['UserListResponse'];
export type UserCounts = Schemas['UserCounts'];
export type UserDetail = Schemas['UserDetail'];
export type UserRecord = Schemas['UserRecordResponse'];
export type UserActivity = Schemas['UserActivityResponse'];
export type SuggestedEmail = Schemas['SuggestedEmailResponse'];
export type CreateUserRequest = Schemas['CreateUserRequest'];
export type CreatedUser = Schemas['CreatedUserResponse'];
export type UpdateUserRequest = Schemas['UpdateUserRequest'];
export type PasswordReset = Schemas['PasswordResetResponse'];
export type Settings = Schemas['SettingsResponse'];
export type UpdateSettingsRequest = Schemas['UpdateSettingsRequest'];
export type LookupUsage = Schemas['LookupUsageResponse'];
export type LookupUsageValue = Schemas['LookupUsageValueResponse'];
export type LookupClassReview = Schemas['LookupClassReviewResponse'];
export type ReplaceLookupsRequest = Schemas['ReplaceLookupsRequest'];
export type LookupValueRequest = Schemas['LookupValueRequest'];
export type AdminOverview = Schemas['AdminOverviewResponse'];
export type OverviewChange = Schemas['OverviewChangeResponse'];

/** Sign-in (sub-project 6): the Sign-in page's settings, the connection test, how sign-in stands, and the Microsoft link. */
export type SignInSettings = Schemas['SignInSettingsResponse'];
export type SignInSettingsRequest = Schemas['SignInSettingsRequest'];
export type SignInTestRequest = Schemas['SignInTestRequest'];
export type SignInTest = Schemas['SignInTestResponse'];
export type SignInStatus = Schemas['SignInStatusResponse'];
export type SignInAccount = Schemas['SignInAccountResponse'];
export type AllowedGroup = Schemas['AllowedGroupResponse'];
export type MicrosoftRefusal = Schemas['MicrosoftRefusal'];
export type MicrosoftLink = Schemas['UserMicrosoftLink'];
export type MicrosoftLinkEvent = Schemas['MicrosoftLinkEventResponse'];

/** Templates (6b): the register, the records made with a template, drafts, the publish review. */
export type TemplateRegister = Schemas['TemplateRegisterResponse'];
export type TemplateRegisterItem = Schemas['TemplateRegisterItemResponse'];
export type TemplateRecords = Schemas['TemplateRecordsResponse'];
export type TemplateRecord = Schemas['TemplateRecordResponse'];
export type TemplateEditor = Schemas['TemplateEditorResponse'];
export type TemplateDraft = Schemas['TemplateDraftResponse'];
export type TemplateDefinition = Schemas['TemplateDefinitionResponse'];
export type PublishedField = Schemas['PublishedFieldResponse'];
export type DraftProblem = Schemas['DraftProblemResponse'];
export type SaveTemplateDraftRequest = Schemas['SaveTemplateDraftRequest'];
export type TemplateReview = Schemas['TemplateReviewResponse'];
export type FieldImpact = Schemas['FieldImpactResponse'];
export type MergeNote = Schemas['MergeNoteResponse'];
export type NewerVersion = Schemas['NewerVersionResponse'];
export type TemplateAppliesTo = Schemas['TemplateAppliesTo'];

/** The audit history (sub-project 7): saves (the events of one SaveChanges), a record's history, the Audit log. */
export type AuditAction = Schemas['AuditAction'];
export type AuditArea = Schemas['AuditArea'];
export type AuditSave = Schemas['AuditSaveResponse'];
export type AuditSaveEvent = Schemas['AuditSaveEventResponse'];
export type AuditField = Schemas['AuditFieldResponse'];
export type AuditRecordRef = Schemas['AuditRecordRefResponse'];
export type AuditAccountRef = Schemas['AuditAccountRefResponse'];
export type AuditSaves = Schemas['AuditSavesResponse'];
export type HistoryKind = Schemas['HistoryKind'];
export type HistoryPerson = Schemas['HistoryPersonResponse'];
export type RecordHistory = Schemas['RecordHistoryResponse'];
export type AuditRetention = Schemas['AuditRetentionResponse'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
export const apiBase = '/api/v1';
