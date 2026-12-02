import { ThemeService } from './services/theme.service';
import { Component, ChangeDetectionStrategy, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';

@Component({
    selector: 'app-root',
    imports: [RouterOutlet],
    changeDetection: ChangeDetectionStrategy.Eager,
    template: '<router-outlet></router-outlet>'
})
export class AppComponent {
  private readonly theme = inject(ThemeService);
  title = 'NobleStep';
}
