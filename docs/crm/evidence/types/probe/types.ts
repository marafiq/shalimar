import type { MutationContracts as Crm, ComponentProps } from '/workspace/shalimar-crm/samples/Shalimar.Crm/Generated/shalimar-types.g';
import type { MutationContracts as Edge } from './edge-types';
type Equal<A,B> = (<T>()=>T extends A?1:2) extends (<T>()=>T extends B?1:2) ? true : false;
type Assert<T extends true> = T;
type ContactStatus = Assert<Equal<Crm['saveContact']['input']['status'], 'Lead'|'Qualified'|'Customer'|'Inactive'>>;
type ContactRoundTrip = Assert<Equal<Crm['saveContact']['input'], Crm['saveContact']['success']>>;
type DealRoundTrip = Assert<Equal<Crm['saveDeal']['input'], Crm['saveDeal']['success']>>;
type CompanyRoundTrip = Assert<Equal<Crm['saveCompany']['input'], Crm['saveCompany']['success']>>;
type TaskRoundTrip = Assert<Equal<Crm['saveTask']['input'], Crm['saveTask']['success']>>;
type Stage = Assert<Equal<Crm['saveDeal']['input']['stage'], 'Lead'|'Qualified'|'Proposal'|'Negotiation'|'Won'|'Lost'>>;
type Kind = Assert<Equal<Crm['saveTask']['input']['type'], 'Call'|'Email'|'FollowUp'|'Meeting'>>;
type Priority = Assert<Equal<Crm['saveTask']['input']['priority'], 'High'|'Medium'|'Low'>>;
type Metadata = Assert<Equal<ComponentProps['dashboardProps']['data']['options']['dealStages'][number]['value'], Crm['saveDeal']['input']['stage']>>;
type NullableRelationship = Assert<Equal<Crm['saveContact']['input']['companyId'], string|null>>;
type RequiredOwner = Assert<Equal<Crm['saveContact']['input']['ownerId'], string>>;
type SpecialNames = Assert<Equal<Edge['saveEdge']['input']['value'], 'Min'|'Max'|'Ω'|'class'>>;
type DirectConverter = Assert<Equal<Edge['saveEdge']['input']['direct'], 'A'|'B'|null>>;
// @ts-expect-error numeric fallback is not available
const badNumber: Crm['saveContact']['input']['status'] = 0;
// @ts-expect-error case variants are not available
const badCase: Crm['saveDeal']['success']['stage'] = 'won';
// @ts-expect-error display label is not wire name
const displayLabel: Crm['saveTask']['input']['type'] = 'Follow-up';
// @ts-expect-error required owner is non-null
const badOwner: Crm['saveContact']['input']['ownerId'] = null;
// @ts-expect-error null tags are not admitted
const badTag: Crm['saveContact']['input']['tags'][number] = null;
// @ts-expect-error strict property converter rejects numbers in outputs too
const badProperty: Edge['saveEdge']['success']['direct'] = 1;
// @ts-expect-error nullable relationship still requires the key
const missing: Pick<Crm['saveContact']['input'], 'companyId'> = {};
