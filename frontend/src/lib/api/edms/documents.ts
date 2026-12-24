import { download, get, getFile, query, send, upload } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type StoredDocument = Schemas["DocumentDto"];
export type DocumentVersion = Schemas["DocumentVersionDto"];
export type Folder = Schemas["FolderDto"];

/** A record of any module that documents are attached to, e.g. "legal", "legal.contract", its id. */
export type RecordRef = Schemas["LinkRequest"];

export interface DocumentFilter {
  folderId?: string;
  text?: string;
  includeArchived?: boolean;
}

export interface NewDocument {
  file: File;
  title: string;
  folderId: string | null;
  category: string | null;
  /** Separated by commas. */
  tags: string;
  retainUntil: string | null;
  comment: string | null;
  /** Attaches it at once. */
  record?: RecordRef;
}

const documents = "/v1/edms/documents";
const folders = "/v1/edms/folders";
const contentOf = (id: string, version: number) => `${documents}/${id}/content${query({ version })}`;

/** "lease, signed" -> ["lease", "signed"] */
export const toTags = (text: string) =>
  text
    .split(",")
    .map((t) => t.trim())
    .filter(Boolean);

export const documentsApi = {
  /** The most the backend gives at a time. */
  limit: 200,
  folders: () => get<Folder[]>(folders),
  addFolder: (request: Schemas["CreateFolderRequest"]) => send<Folder>("POST", folders, request),

  search: (filter: DocumentFilter) => get<StoredDocument[]>(`${documents}${query({ ...filter })}`),
  ofRecord: (record: RecordRef) => get<StoredDocument[]>(`${documents}${query({ ...record })}`),
  document: (id: string) => get<StoredDocument>(`${documents}/${id}`),
  add: ({ record, tags, ...fields }: NewDocument) =>
    upload<StoredDocument>(documents, {
      ...fields,
      ...record,
      tags: toTags(tags),
    }),
  addVersion: (id: string, file: File, comment: string | null) =>
    upload<StoredDocument>(`${documents}/${id}/versions`, { file, comment }),
  update: (id: string, request: Schemas["UpdateDocumentRequest"]) =>
    send<StoredDocument>("PUT", `${documents}/${id}`, request),
  unlink: (id: string, linkId: string) =>
    send<StoredDocument>("DELETE", `${documents}/${id}/links/${linkId}`, {}),
  hold: (id: string, hold: boolean) =>
    send<StoredDocument>("POST", `${documents}/${id}/legal-hold`, { hold }),
  retain: (id: string, retainUntil: string) =>
    send<StoredDocument>("POST", `${documents}/${id}/retention`, { retainUntil }),
  archive: (id: string) => send<StoredDocument>("POST", `${documents}/${id}/archive`, {}),

  file: (id: string, version: number) => getFile(contentOf(id, version)),
  download: (id: string, version: DocumentVersion) =>
    download(contentOf(id, version.versionNo), version.fileName),
};
