import { AfterViewInit, Directive, ElementRef, EventEmitter, HostListener, OnDestroy, Output, inject } from '@angular/core';

@Directive({ selector: '[nsFocusDialog]', host: { role: 'dialog', 'aria-modal': 'true', tabindex: '-1' } })
export class FocusDialogDirective implements AfterViewInit, OnDestroy {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly origen = document.activeElement as HTMLElement | null;
  private readonly overflow = document.body.style.overflow;
  @Output() dismiss = new EventEmitter<void>();

  ngAfterViewInit(): void {
    document.body.style.overflow = 'hidden';
    queueMicrotask(() => this.host.nativeElement.focus());
  }

  @HostListener('keydown', ['$event'])
  teclado(event: KeyboardEvent): void {
    if (event.key === 'Escape') { event.preventDefault(); event.stopPropagation(); this.dismiss.emit(); }
    if (event.key !== 'Tab') return;
    const elementos = Array.from(this.host.nativeElement.querySelectorAll<HTMLElement>(
      'button:not([disabled]), a[href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex="0"]'
    )).filter(elemento => elemento.getClientRects().length > 0);
    const primero = elementos[0];
    const ultimo = elementos[elementos.length - 1];
    if (!primero) { event.preventDefault(); return; }
    if (event.shiftKey && (document.activeElement === primero || document.activeElement === this.host.nativeElement)) {
      event.preventDefault(); ultimo.focus();
    } else if (!event.shiftKey && (document.activeElement === ultimo || document.activeElement === this.host.nativeElement)) {
      event.preventDefault(); primero.focus();
    }
  }

  ngOnDestroy(): void {
    document.body.style.overflow = this.overflow;
    this.origen?.focus();
  }
}
