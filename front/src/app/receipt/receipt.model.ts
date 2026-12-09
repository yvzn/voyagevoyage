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
