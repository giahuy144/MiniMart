import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';

@Injectable({ providedIn: 'root' })
export class SupplierService {
  private readonly apiUrl = `${environment.apiUrl}/api/suppliers`;

  constructor(private http: HttpClient) {}

  getSuppliers() {
    return this.http.get<any>(this.apiUrl);
  }

  createSupplier(data: any) {
    return this.http.post<any>(this.apiUrl, data);
  }
}