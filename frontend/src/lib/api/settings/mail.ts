import { get, getFile, query, send, upload } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type Mail = Schemas["MailDto"];

const mail = "/v1/iam/mail";

export const mailApi = {
  /** Whether the server can send at all. */
  setup: () => get<Schemas["MailSetupDto"]>(`${mail}/setup`),
  /** The newest first; everyone's, or only what the user sent. */
  list: (filter: { reference?: string; take?: number } = {}) => get<Mail[]>(mail + query(filter)),
  send: (message: { to: string; subject: string; body: string; reference: string; file: File }) =>
    upload<Mail>(mail, message),
  file: (id: string) => getFile(`${mail}/${id}/file`),
  retry: (id: string) => send<Mail>("POST", `${mail}/${id}/retry`, {}),
};
