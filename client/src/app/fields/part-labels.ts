/**
 * The names of the parts of the object-shaped types, as their editors label them and as the edit page names a part an
 * error is about ("Environments · row 1 · IP address"). The keys are the parts' keys in the value (spec 1, 4.4).
 */
export const PART_LABELS: Readonly<Record<string, Readonly<Record<string, string>>>> = {
  url: { label: 'Link text', url: 'Address' },
  externalReference: { externalId: 'ID', name: 'Name', url: 'Address', source: 'Source' },
  recordLink: { recordId: 'System', linkType: 'Link type' },
  attachment: { attachmentIds: 'Files' },
  contact: { name: 'Name', role: 'Role', phone: 'Phone', email: 'Email', directoryUrl: 'Directory link', isInternal: 'Internal or external' },
  server: { environment: 'Environment', host: 'Host name', aliases: 'DNS aliases', platform: 'Platform', ips: 'IP address', role: 'Role', url: 'URL', notes: 'Notes' },
  certificate: { subject: 'Subject', issuer: 'Issuer', thumbprint: 'Thumbprint', expiresOn: 'Expires', installedOn: 'Installed on', renewalNotes: 'Renewal notes' },
  secret: { name: 'Name', usedBy: 'Used by', location: 'Vault location', owner: 'Owner', expiresOn: 'Expires' },
};

/** The label of a part of a type's value: "Host name" for a server's "host"; the key itself for one it doesn't list. */
export function partLabel(type: string, part: string): string {
  return (Object.hasOwn(PART_LABELS, type) && Object.hasOwn(PART_LABELS[type]!, part) ? PART_LABELS[type]![part] : undefined) ?? part;
}
