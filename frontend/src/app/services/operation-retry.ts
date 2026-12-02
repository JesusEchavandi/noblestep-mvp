export class OperationRetry {
  private pending?: { body: string; key: string };

  keyFor(payload: unknown): string {
    const body = JSON.stringify(payload);
    if (this.pending?.body !== body) {
      this.pending = { body, key: crypto.randomUUID() };
    }
    return this.pending.key;
  }

  complete(key: string): void {
    if (this.pending?.key === key) this.pending = undefined;
  }
}
