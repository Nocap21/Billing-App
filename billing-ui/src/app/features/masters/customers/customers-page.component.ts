import { Component } from '@angular/core';
import { PartyMasterComponent } from '../../../shared/components/party-master/party-master.component';

@Component({
  selector: 'app-customers-page',
  standalone: true,
  imports: [PartyMasterComponent],
  template: `<app-party-master mode="customer" />`,
})
export class CustomersPageComponent {}
