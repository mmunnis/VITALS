import { HttpErrorResponse } from '@angular/common/http';
import { harbor } from '../testing';
import { checkFile, extensionOf, fileUses, kindName, plateCode, uploadFailure } from './files';

const LIMITS = { maxBytes: 25 * 1024 * 1024, maxSizeText: '25 MB', extensions: ['png', 'jpg', 'pdf', 'docx', 'zip'] };
const file = (name: string, size = 1000) => ({ name, size });
const refused = (status: number, body: unknown) => new HttpErrorResponse({ status, error: body });

describe('files', () => {
  it('name their kind and plate as people read them', () => {
    expect(['harbor.PNG', 'Contract.docx', 'notes', 'x.log'].map(extensionOf)).toEqual(['png', 'docx', '', 'log']);
    expect(['harbor.PNG', 'Contract.docx', 'notes', 'x.dat'].map(kindName)).toEqual(['PNG image', 'Word document', 'File', 'DAT file']);
    expect(['a.jpeg', 'b.xlsx', 'c'].map(plateCode)).toEqual(['JPEG', 'XLSX', 'FILE']);
  });

  it('refuse before sending a file of a type that runs scripts, one not allowed, one without a type, and one too large', () => {
    expect(checkFile(file('harbor-network.svg'), LIMITS)).toEqual({ title: 'SVG files aren’t allowed.', fix: 'They can run scripts in a browser. Save it as PNG or PDF and add that instead.' });
    expect(checkFile(file('notes.rtf'), LIMITS)).toEqual({ title: '.rtf files aren’t allowed here.', fix: 'VITALS takes PNG, JPG, PDF, DOCX and ZIP. Ask a VITALS administrator if you need another type.' });
    expect(checkFile(file('README'), LIMITS)?.title).toBe('The file needs an extension.');
    expect(checkFile(file('payroll-run-recording.zip', 31.4 * 1024 * 1024), LIMITS)).toEqual({ title: 'It’s 31.4 MB, larger than 25 MB.', fix: 'Files can be up to 25 MB. Compress it or split it, then add it again.' });
    expect(checkFile(file('payroll-calendar-2027.pdf', 9.8 * 1024 * 1024), LIMITS)).toBeNull();
  });

  it('say why the API refused a file, and when one stopped and can be sent again', () => {
    expect(uploadFailure(refused(400, { title: 'Invalid', errors: { file: ['The file’s content is not a .pdf file.'.replace('’', "'")] } }), 'invoice.pdf')).toEqual({
      refusal: { title: 'Its content isn’t a PDF, though its name ends in .pdf.', fix: 'It may be damaged, or another kind of file renamed. Open it to check, save it again as PDF, then add it.' },
      stopped: false,
    });
    expect(uploadFailure(refused(400, { errors: { file: ['The file is empty.'] } }), 'empty.txt')).toEqual({ refusal: { title: 'The file is empty.', fix: null }, stopped: false });
    expect(uploadFailure(refused(413, { title: 'The file is larger than the limit of 25 MB.' }), 'big.zip').refusal.title).toBe('The file is larger than the limit of 25 MB.');
    expect(uploadFailure(refused(0, null), 'a.pdf')).toEqual({
      refusal: { title: 'VITALS couldn’t reach the server. The file wasn’t saved.', fix: 'Check your connection, then try again. It starts from the beginning.' },
      stopped: true,
    });
    expect(uploadFailure(refused(503, null), 'a.pdf').stopped).toBe(true);
    expect(uploadFailure(refused(403, null), 'a.pdf').refusal.title).toBe('Your role can’t add files.');
  });

  it('stop, to be sent again, a file the server was too busy for, gave up waiting on, or that a lapsed session lost', () => {
    expect(uploadFailure(refused(429, null), 'a.pdf')).toEqual({ refusal: { title: 'Too many uploads at once. The file wasn’t saved.', fix: 'Try again in a minute.' }, stopped: true });
    expect(uploadFailure(refused(408, null), 'a.pdf')).toEqual({ refusal: { title: 'The server stopped waiting for the file. It wasn’t saved.', fix: 'Try again. It starts from the beginning.' }, stopped: true });
    expect(uploadFailure(refused(401, null), 'a.pdf')).toEqual({ refusal: { title: 'Your session ended. The file wasn’t saved.', fix: 'Sign in again, then add it again.' }, stopped: true });
  });

  it('find where the record uses each file: an image in rich text, or a file in an attachment field', () => {
    const image = '0199b1a0-0000-7000-8000-00000000d1a6';
    const runbook = '0199b1a0-0000-7000-8000-0000000000f1';
    const record = harbor();
    const withFiles = {
      layout: [...record.layout, { key: 'ops', title: 'Operations', order: 90, source: 'record' as const, fields: [{ key: 'runbooks', section: 'ops', label: 'Runbooks', type: 'attachment', settings: null, help: null, required: false, order: 10, pinned: false, source: 'record' as const }] }],
      values: { ...record.values, longDescription: `<p>See</p><img src="attachment:${image.toUpperCase()}" alt="Diagram">`, runbooks: { id: 'r', attachmentIds: [runbook] } },
    };

    const uses = fileUses(withFiles);

    expect(uses.get(image)).toEqual([{ fieldKey: 'longDescription', label: 'Long description', section: 'Overview', how: 'image' }]);
    expect(uses.get(runbook)).toEqual([{ fieldKey: 'runbooks', label: 'Runbooks', section: 'Operations', how: 'file' }]);
  });
});
