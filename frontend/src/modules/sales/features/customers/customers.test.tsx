import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import type { CustomerDto, CustomerRequest } from '@shared/api/generated/sales/model';
import { env } from '@shared/config/env';
import { renderWithProviders } from '@test/render';
import { server } from '@test/setup';
import { CustomersPage } from '.';

const url = `${env.apiBaseUrl}/sales/customers`;
const manage = ['Sales.Customers.View', 'Sales.Customers.Manage'];

/** In-memory backend for the customers endpoints, scoped to these tests (dev mode uses the real API). */
function mockCustomersApi(initial: CustomerDto[] = []) {
  let customers = [...initial];
  const toDto = (id: string, body: CustomerRequest): CustomerDto => ({
    id,
    ...body,
    email: body.email.toLowerCase(),
    createdAtUtc: '2026-12-07T10:00:00Z',
    updatedAtUtc: null,
  });

  server.use(
    http.get(url, () => HttpResponse.json({ items: customers, totalCount: customers.length, page: 1, pageSize: 10 })),
    http.post(url, async ({ request }) => {
      const body = (await request.json()) as CustomerRequest;
      if (customers.some((c) => c.email === body.email.toLowerCase())) {
        return HttpResponse.json({ title: 'Conflict', status: 409, errors: { Email: ['taken'] } }, { status: 409 });
      }
      const created = toDto(`id-${customers.length + 1}`, body);
      customers = [...customers, created];
      return HttpResponse.json(created, { status: 201 });
    }),
    http.put(`${url}/:id`, async ({ params, request }) => {
      const updated = toDto(String(params.id), (await request.json()) as CustomerRequest);
      customers = customers.map((c) => (c.id === params.id ? updated : c));
      return HttpResponse.json(updated);
    }),
    http.delete(`${url}/:id`, ({ params }) => {
      customers = customers.filter((c) => c.id !== params.id);
      return new HttpResponse(null, { status: 204 });
    }),
  );
}

const ahmed: CustomerDto = {
  id: 'id-1',
  name: 'Ahmed Ali',
  email: 'ahmed@example.com',
  phone: '+20 100 123 4567',
  createdAtUtc: '2026-12-07T10:00:00Z',
  updatedAtUtc: null,
};

describe('customers', () => {
  it('lists customers with name, email and phone', async () => {
    mockCustomersApi([ahmed]);
    renderWithProviders(<CustomersPage />, { permissions: manage });

    expect(screen.getByRole('heading', { level: 1, name: 'Customers' })).toBeInTheDocument();
    const row = (await screen.findByText('Ahmed Ali')).closest('tr')!;
    expect(within(row).getByText('ahmed@example.com')).toBeInTheDocument();
    expect(within(row).getByText('+20 100 123 4567')).toBeInTheDocument();
  });

  it('shows the empty state when there are no customers', async () => {
    mockCustomersApi();
    renderWithProviders(<CustomersPage />, { permissions: manage });
    expect(await screen.findByText('No customers yet')).toBeInTheDocument();
  });

  it('creates a customer, validating input first', async () => {
    mockCustomersApi();
    const user = userEvent.setup();
    renderWithProviders(<CustomersPage />, { permissions: manage });

    await user.click(await screen.findByRole('button', { name: 'New customer' }));
    await user.click(screen.getByRole('button', { name: 'Save' }));
    expect(await screen.findByText('Name is required.')).toBeInTheDocument();

    await user.type(screen.getByLabelText(/Name/), 'Sara Hassan');
    await user.type(screen.getByLabelText(/Email/), 'sara@example.com');
    await user.type(screen.getByLabelText(/Phone/), '01012345678');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(await screen.findByText('Sara Hassan')).toBeInTheDocument();
  });

  it('shows the server conflict on the email field', async () => {
    mockCustomersApi([ahmed]);
    const user = userEvent.setup();
    renderWithProviders(<CustomersPage />, { permissions: manage });

    await user.click(await screen.findByRole('button', { name: 'New customer' }));
    await user.type(screen.getByLabelText(/Name/), 'Someone');
    await user.type(screen.getByLabelText(/Email/), 'AHMED@example.com');
    await user.type(screen.getByLabelText(/Phone/), '0123456');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(await screen.findByText('Another customer already uses this email.')).toBeInTheDocument();
  });

  it('edits a customer', async () => {
    mockCustomersApi([ahmed]);
    const user = userEvent.setup();
    renderWithProviders(<CustomersPage />, { permissions: manage });

    await user.click(await screen.findByRole('button', { name: 'Edit Ahmed Ali' }));
    const name = screen.getByLabelText(/Name/);
    expect(name).toHaveValue('Ahmed Ali');
    await user.clear(name);
    await user.type(name, 'Ahmed Mostafa');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(await screen.findByText('Ahmed Mostafa')).toBeInTheDocument();
  });

  it('deletes a customer after confirmation', async () => {
    mockCustomersApi([ahmed]);
    const user = userEvent.setup();
    renderWithProviders(<CustomersPage />, { permissions: manage });

    await user.click(await screen.findByRole('button', { name: 'Delete Ahmed Ali' }));
    expect(screen.getByText('Delete Ahmed Ali? This cannot be undone.')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Delete' }));

    await waitFor(() => expect(screen.queryByText('Ahmed Ali')).not.toBeInTheDocument());
    expect(await screen.findByText('No customers yet')).toBeInTheDocument();
  });

  it('hides write actions without the manage permission', async () => {
    mockCustomersApi([ahmed]);
    renderWithProviders(<CustomersPage />, { permissions: ['Sales.Customers.View'] });

    expect(await screen.findByText('Ahmed Ali')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'New customer' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Edit Ahmed Ali' })).not.toBeInTheDocument();
  });
});
