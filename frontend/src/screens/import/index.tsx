"use client";

import { ImportScreen } from "./import-screen";
import {
  accountsImport,
  customersImport,
  employeesImport,
  itemsImport,
  studentsImport,
  suppliersImport,
} from "./kinds";

export const ImportAccounts = () => <ImportScreen kind={accountsImport} />;
export const ImportCustomers = () => <ImportScreen kind={customersImport} />;
export const ImportSuppliers = () => <ImportScreen kind={suppliersImport} />;
export const ImportItems = () => <ImportScreen kind={itemsImport} />;
export const ImportEmployees = () => <ImportScreen kind={employeesImport} />;
export const ImportStudents = () => <ImportScreen kind={studentsImport} />;
