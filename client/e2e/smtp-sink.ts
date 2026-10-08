// A mail relay for the end-to-end tests that keeps every message it is given and sends nothing anywhere: it listens on
// 127.0.0.1 on a free port the system picks, speaks just enough SMTP for VITALS (plain text, no sign-in), and can refuse
// chosen recipients the way a relay refuses an unknown mailbox. The test starts it and closes it; nothing else does.
import { type Server, type Socket, createServer } from 'node:net';

/** A message the sink was given: who from, to whom, and the message as sent (headers and body). */
export interface SunkMessage {
  readonly from: string;
  readonly to: readonly string[];
  readonly data: string;
}

export interface SmtpSink {
  readonly port: number;
  readonly messages: SunkMessage[];
  /** Addresses (lower case) it answers 550 to, as a relay does for a mailbox it doesn't know. */
  readonly refused: Set<string>;
  close(): Promise<void>;
}

const address = (text: string) => /<([^>]*)>/.exec(text)?.[1]?.trim().toLowerCase() ?? '';

function converse(socket: Socket, messages: SunkMessage[], refused: ReadonlySet<string>): void {
  let from = '';
  let to: string[] = [];
  let data: string[] | null = null;
  let pending = '';
  const say = (line: string) => socket.write(`${line}\r\n`);

  socket.setEncoding('utf8');
  say('220 vitals-e2e-sink ESMTP ready');
  socket.on('data', (chunk: string) => {
    pending += chunk;
    let end: number;
    while ((end = pending.indexOf('\r\n')) >= 0) {
      const line = pending.slice(0, end);
      pending = pending.slice(end + 2);
      if (data) {
        if (line === '.') {
          messages.push({ from, to, data: data.join('\r\n') });
          data = null;
          to = [];
          say('250 2.0.0 Kept');
        } else {
          data.push(line.startsWith('..') ? line.slice(1) : line);
        }

        continue;
      }

      const verb = line.slice(0, 4).toUpperCase();
      if (verb === 'EHLO') {
        say('250-vitals-e2e-sink');
        say('250-8BITMIME');
        say('250 SMTPUTF8');
      } else if (verb === 'HELO') {
        say('250 vitals-e2e-sink');
      } else if (verb === 'MAIL') {
        from = address(line);
        to = [];
        say('250 2.1.0 OK');
      } else if (verb === 'RCPT') {
        const rcpt = address(line);
        if (refused.has(rcpt)) {
          say(`550 5.1.1 <${rcpt}>: no such mailbox`);
        } else {
          to.push(rcpt);
          say('250 2.1.5 OK');
        }
      } else if (verb === 'DATA') {
        data = [];
        say('354 End data with <CR><LF>.<CR><LF>');
      } else if (verb === 'RSET') {
        from = '';
        to = [];
        say('250 2.0.0 OK');
      } else if (verb === 'NOOP') {
        say('250 2.0.0 OK');
      } else if (verb === 'QUIT') {
        say('221 2.0.0 Bye');
        socket.end();
      } else {
        say('502 5.5.2 Not implemented');
      }
    }
  });
  socket.on('error', () => socket.destroy());
}

/** Starts a sink on 127.0.0.1 on a free port. */
export async function startSmtpSink(): Promise<SmtpSink> {
  const sockets = new Set<Socket>();
  const messages: SunkMessage[] = [];
  const refused = new Set<string>();
  const server: Server = createServer((socket) => {
    sockets.add(socket);
    socket.on('close', () => sockets.delete(socket));
    converse(socket, messages, refused);
  });
  await new Promise<void>((done) => server.listen(0, '127.0.0.1', done));
  const info = server.address();
  return {
    port: typeof info === 'object' && info ? info.port : 0,
    messages,
    refused,
    close: () =>
      new Promise((done) => {
        sockets.forEach((s) => s.destroy());
        server.close(() => done());
      }),
  };
}
