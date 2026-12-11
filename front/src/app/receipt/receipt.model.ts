export type ReceiptLinkedEntityType = 'expense';

export interface Receipt {
  id: string;
  linkedEntityType: ReceiptLinkedEntityType;
  linkedEntityId: string;
  fileName: string;
  contentType: string;
  uploadedAt: string; // ISO 8601 timestamp
  /** Only in the upload response of a meal, train or hotel receipt that does not match the expense. */
  ocrCheck?: ReceiptOcrCheck;
  /** Only in the upload response, when the user already has a receipt with the same content or file name. */
  duplicateCheck?: ReceiptDuplicateCheck;
}

/** sameFile: identical content (even renamed); sameFileName: same name, different or unknown content. */
export type ReceiptDuplicateReason = 'sameFile' | 'sameFileName';

export interface ReceiptDuplicateMatch {
  /** The existing receipt that matches. */
  receiptId: string;
  /** The expense the existing receipt is attached to. */
  expenseId: string;
  fileName: string;
  uploadedAt: string; // ISO 8601 timestamp
  reason: ReceiptDuplicateReason;
}

export interface ReceiptDuplicateCheck {
  matches: ReceiptDuplicateMatch[];
}

export type ReceiptOcrField = 'date' | 'amount';

export interface ReceiptOcrMismatch {
  field: ReceiptOcrField;
  /** Value entered by the user: YYYY-MM-DD for dates, "24.50" for amounts. */
  expenseValue: string;
  /** Value read on the receipt, same format. */
  receiptValue: string;
}

export interface ReceiptOcrCheck {
  mismatches: ReceiptOcrMismatch[];
}
