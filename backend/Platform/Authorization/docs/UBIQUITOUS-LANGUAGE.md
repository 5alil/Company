# Authorization - Ubiquitous Language

Glossary of the terms used by the Authorization bounded context, shared by domain experts and developers.

| Term | Meaning |
|---|---|
| Permission | The unit of enforcement: a code `Module.Resource.Action`, e.g. `Sales.Customers.View`, with an Arabic and an English name. Declared by the service that enforces it. |
| Service (module) | The owner of a set of permissions; the first part of every code it declares (`Sales`, `Inventory`, `Identity`, `Authorization`). |
| Permissions manifest | The full list of a service's permissions, published by the service at every start. Its version is a hash of the content. |
| Permission catalog | Every service with the permissions of its latest manifest. What admins build roles from. |
| Deprecated permission | A permission the service no longer declares. Kept (not deleted) so roles using it can be reviewed; cannot be added to a role again; still granted while a role holds it. Active again if the service declares it again. |
| Role | A named set of permissions made by an admin, e.g. "Sales clerk". The only way to give access (no permission is given to a user directly). Names are unique, ignoring case. |
| System role | A role defined in code ("Platform Administrator"): cannot be edited or deleted through the API. |
| Platform Administrator | The system role with the Identity and Authorization admin permissions. Its last active holder cannot lose it. |
| Seed role | An ordinary (editable) role created at start from configuration (`AuthZ:Seed:Roles`) and given to the seeded administrator, e.g. business access for a local demo. |
| User access | Authorization's copy of an Identity user (name, email, active or not) with the roles assigned to them. |
| Role assignment | A role given to a user, with who gave it and when. |
| Effective permissions | The union of the permissions of a user's roles; empty for a deactivated user. |
| Permissions snapshot | A user's effective permissions with a version, published on the compacted topic `authz.effective-permissions.v1` after every change that affects them. |
| Permission cache | The in-memory copy of every user's latest snapshot, kept by each service and Web.Bff. Ready once the topic was read to its end; before that every check fails. |
| Fail closed | No permission is granted when in doubt: unknown user, missing permission or a cache still loading answer `403`. |
| Reconcile | After a start, AuthZ compares the snapshots on the topic with the database and republishes the missing or different ones (e.g. after Kafka was wiped). |
