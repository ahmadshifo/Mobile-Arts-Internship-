# MobiBox Lite AWS staging runbook

## Build context

This runbook records the manual ECS on Fargate deployment as each AWS resource is created and verified. Complete the verification gate for each step before starting the next step.

| Setting | Value | Status |
|---|---|---|
| AWS region | Europe (Stockholm), `eu-north-1` | Verified with the authenticated AWS CLI |
| AWS account | `038454221581` | Verified with AWS STS |
| Human access | Google 2-Step Verification and assumed `AccountFullAccessRole` | Verified from user screenshot and AWS STS |
| Availability Zones | `eu-north-1a`, `eu-north-1b` | Available and proposed for the VPC |
| Fargate On-Demand vCPU quota | 30 vCPUs | Verified applied quota in Stockholm |
| Resource name prefix | `mobibox-staging-` | Planned |
| Project tag | `MobiBoxLite` | Planned |
| Environment tag | `staging` | Planned |
| Owner tag | `Ahmad Sharafeddine` | Confirmed as part of the agreed naming and tagging plan |
| AWS account plan and remaining credit | Free account plan, USD 99 credit, 181 days remaining | Confirmed by user on 2026-12-23 |
| Monthly budget and notification recipients | USD 75 gross usage before credits | User confirmed the suggested budget, learning-only Free plan use, and short-lived deployment. Notification recipients are pending |
| Public staging hostname | Pending | Pending DNS access |
| GitHub repository and base branch | `ahmadshifo/Mobile-Arts-Internship-`, `main` (`aa13c43`) | Repository confirmed by user, default branch and ancestry verified |
| Working branch | `feature/aws-ecs` | Published to GitHub from the Docker baseline and tracking `github/feature/aws-ecs` |
| Starting Docker revision | `055cf56` | Verified local revision |

### Recording evidence

- Create infrastructure manually in the AWS Console and record the actual resource name, ID or ARN, region, settings, tags, and reason for each non-default setting.
- Add screenshots of the important console screens to `docs/aws-runbook-assets/` as they become available.
- Record inherited and AWS-managed resource names and any naming or tagging limitations in the inventory.
- Record secret ARNs and sensitive configuration references. Keep credential values, access tokens, MFA codes, and private keys in their designated secure storage.

### Design decisions to confirm

| Decision | Proposed choice | Reason |
|---|---|---|
| Application images | Frontend, API, and separate migrator images in private ECR, tagged with Git commit SHA | The existing Dockerfiles support these targets |
| Database image | Private ECR copy of official `mysql:8` | ECS pulls from ECR at runtime |
| Service discovery | Service Connect aliases `api:8080` and `mysql:3306`, plus private DNS for the standalone migrator | Standalone ECS tasks cannot use Service Connect aliases |
| Naming exceptions | Required short Service Connect aliases and specified CloudWatch log paths | Preserve application endpoint names and reconcile with the resource prefix |
| IAM exceptions | ECR authorization token action requires account-level resource scope. MySQL task role requires scoped EFS mount and write permissions | AWS service authorization requirements |
| Public DNS | A controlled staging subdomain delegated to Route 53 | ACM DNS validation requires control of DNS records |
| MySQL task capacity | Determine at provisioning, with an initial planning estimate of 1 vCPU and 2 GB | Account for MySQL, Service Connect, and the EFS supervisor |
| Database cutover | Confirm whether to migrate existing EC2 records into staging. Back up the old database before retiring EC2 | Preserve data according to the agreed staging requirements |

## Step 1 — Preparation and account verification

- [x] Inspect the current Docker deployment repository and identify its verified baseline.
- [x] Create the local `feature/aws-ecs` branch from that baseline.
- [x] Create this runbook skeleton.
- [x] Confirm the GitHub repository, its `main` branch, and the local working baseline. The GitHub `main` is an ancestor of the verified local Docker revision, with the completed Docker work still on local history. Coordinate the merge order for the final pull request.
- [x] Publish the working branch to GitHub and confirm upstream tracking.
- [x] Check the 28 existing committed revisions for the current local database and JWT credential values before publishing. No matching values or tracked private environment/key filenames were found.
- [x] Verify AWS account plan, credit balance, and expiration. User confirmed the Free account plan with USD 99 in remaining credits and 181 days remaining on 2026-12-23.
- [x] Verify non-root account access and MFA. Google 2-Step Verification was confirmed from the user's screenshot on 2026-12-23. AWS STS identified an assumed `AccountFullAccessRole`.
- [x] Confirm Stockholm as the AWS region. Available AZs are `eu-north-1a`, `eu-north-1b`, and `eu-north-1c`. The applied Fargate On-Demand vCPU quota is 30.
- [x] Confirm the resource prefix and three mandatory tags. Use prefixed ECR repository names and retain the prescribed CloudWatch paths and short Service Connect aliases. Record any instructor-approved naming exceptions.
- [ ] Confirm the staging domain and DNS ownership or delegation. An instructor-controlled subdomain delegated to a public Route 53 hosted zone satisfies the ACM and alias-record requirements.
- [ ] Confirm notification recipients. The agreed monthly gross-usage budget is USD 75. User confirmed the Free plan will be retained and staging will run for a short learning and verification period.
- [x] Install and verify AWS CLI v2.44.7 for the current Windows user.
- [x] Authenticate the AWS CLI with temporary credentials using the `mobibox-staging` profile and verify the intended account and region with AWS STS and the CLI profile.

**Gate** Confirm the account, region, cost limits, identity, domain, repository, naming, and tagging plan.

## Step 2 — Application changes

- [ ] Support ALB forwarded HTTPS headers while preserving the local Docker configuration.
- [ ] Persist shared Data Protection keys in MySQL and create the corresponding EF Core migration.
- [ ] Preserve API and frontend health endpoints, including the public `/api/health` response.
- [ ] Verify the relative browser API URL and internal Service Connect API URL.
- [ ] Build and run local TypeScript, backend, migration, and authentication checks.

**Gate** Both app builds, migrations, and relevant local checks pass.

## Step 3 — VPC and security groups

- [ ] Create the VPC, two public subnets, two private subnets, internet gateway, one zonal NAT gateway, its Elastic IP, and route tables across two AZs.
- [ ] Create the ALB, frontend, API, MySQL, and EFS security groups.
- [ ] Restrict private ingress to the required peer security groups and allow the required AWS HTTPS egress via NAT.

**Gate** Record the VPC, subnets, routing, NAT, and security group settings with evidence.

## Step 4 — Private ECR

- [ ] Create frontend, API, migrator, and MySQL repositories with the agreed names and tags.
- [ ] Configure scan on push and lifecycle rules retaining ten images.
- [ ] Push the Git SHA-tagged app images and the official MySQL 8 image from the local machine.

**Gate** Verify the four image locations, tags, scanning, and retention settings.

## Step 5 — Secrets, IAM, ECS cluster and logs

- [ ] Store the database passwords, JWT key, and seed Admin password in Secrets Manager.
- [ ] Scope the task execution policy to the project repositories, log streams, and secret ARNs.
- [ ] Create the MySQL task role with specific EFS mount and write permission, and use empty app task roles where needed.
- [ ] Create a Fargate cluster with Container Insights and a Cloud Map Service Connect namespace.
- [ ] Create the application log groups with fourteen-day retention, including migrator logs.

**Gate** Verify IAM policies, secret references, cluster, namespace, and log group settings.

## Step 6 — EFS, MySQL and AWS Backup

- [ ] Create encrypted EFS with a mount target in each private AZ.
- [ ] Create the MySQL access point at `/mysql-data` with UID and GID 999.
- [ ] Create the MySQL task definition with an IAM-authorized, transit-encrypted EFS mount at `/var/lib/mysql`, secret references, and a MySQL health check.
- [ ] Create one private MySQL task as a Service Connect client and server, using the `mysql:3306` alias.
- [ ] Set MySQL deployment minimum healthy percent to 0 and maximum to 100 and provide private DNS for the migrator.
- [ ] Create the daily AWS Backup plan with seven-day retention and include the EFS file system.

**Gate** Verify one healthy MySQL task, EFS mount, private networking, and active backup plan.

## Step 7 — One-off migrations

- [ ] Create the migrator task definition and configure private database connectivity.
- [ ] Run the task in the private subnets and inspect its CloudWatch logs.
- [ ] Record the successful task ARN and exit code.

**Gate** Migration task exits with code 0.

## Step 8 — ALB, ACM certificate, and Route 53

- [ ] Create IP target groups for API port 8080 with `/health` and frontend port 3000 with `/api/health`.
- [ ] Create the internet-facing ALB across both public subnets.
- [ ] Validate the ACM certificate using DNS and configure HTTP redirect and HTTPS listeners.
- [ ] Route `/api/*` to the API target group and all default traffic to the frontend target group.
- [ ] Point the public staging domain to the ALB using a Route 53 alias.

**Gate** Verify the certificate, DNS, ALB listeners, and target group configuration.

## Step 9 — API and frontend ECS services

- [ ] Create API task definition with 0.5 vCPU, 1 GB RAM, port 8080, secrets, and logs.
- [ ] Create two private API tasks across two AZs, with Service Connect client/server, API target group, and circuit breaker rollback.
- [ ] Create frontend task definition with 0.25 vCPU, 0.5 GB RAM, port 3000, and internal API configuration.
- [ ] Create two private frontend tasks across two AZs, with Service Connect client, frontend target group, and circuit breaker rollback.
- [ ] Export the MySQL, migrator, API, and frontend task definitions to `deploy/task-definitions/`.

**Gate** Verify three healthy ECS services, healthy ALB targets, and disabled public IP assignment for all tasks.

## Step 10 — Scaling, alarms, and cost controls

- [ ] Set API and frontend target tracking to 60% CPU with a minimum of two and a maximum of four tasks.
- [ ] Verify MySQL stays at one task and app deployment circuit breakers are enabled.
- [ ] Configure SNS and confirm notification subscriptions.
- [ ] Configure ALB 5xx, unhealthy target, and zero MySQL running tasks alarms.
- [ ] Verify the AWS Budgets monthly alert and notification recipients.
- [ ] Record fixed NAT and ALB charges and other estimated costs.

**Gate** Verify scaling policies, alarms, subscriptions, log retention, and budget alert.

## Step 11 — GitHub Actions and OIDC

- [ ] Manually create the GitHub OIDC identity provider and deploy role with repository and main-branch trust.
- [ ] Restrict deployment role permissions to the necessary ECR repositories, ECS services and task families, and role references.
- [ ] Create the GitHub Actions workflow with SHA-tagged builds/pushes, migrator registration and execution, exit-code verification, API/frontend revision registration, and service deployment verification.
- [ ] Demonstrate an approved merge to main and verify the new revisions become healthy.

**Gate** Verify a successful OIDC deployment from the GitHub workflow.

## Step 12 — Acceptance, cutover and handoff

- [ ] Verify HTTPS and HTTP-to-HTTPS redirect on the public staging domain.
- [ ] Verify API and frontend routes through the same ALB.
- [ ] Verify three healthy services and private task IPs.
- [ ] Verify MySQL connectivity through the allowed security groups.
- [ ] Save a Service, replace the MySQL task, and verify the saved record.
- [ ] Restore an EFS backup to an isolated recovery filesystem and verify recovered MySQL data.
- [ ] Verify login, refresh, and shared Data Protection across both API tasks.
- [ ] Stop one API task and verify continued application availability.
- [ ] Verify a controlled bad deployment rolls back to the previous revision.
- [ ] Audit repository history, task definitions, workflow, and images for exposed secrets.
- [ ] Verify budget alarms and resource names and tags.
- [ ] Complete the inventory, screenshot evidence, cleanup checklist, and pull request.
- [ ] Back up, verify the cutover, and retire the old EC2 deployment.
- [ ] Demonstrate the public app, API task failure recovery, and pipeline deployment.

**Gate** All acceptance evidence is recorded and reviewed.

## Resource creation journal

Add one row when a resource is created or a pre-existing resource is selected. Use the actual creation sequence and link each setting to its console evidence.

| Order | Date | Resource type | Actual name | ID or ARN | Chosen settings | Reason for non-default settings | Evidence | Verified |
|---|---|---|---|---|---|---|---|---|
| | | | | | | | | |

## Screenshot register

| Step | Screen | Evidence path | Verified setting |
|---|---|---|---|
| | | | |

## Cost review

Record the approved monthly budget, current credit balance, and actual regional cost estimates before provisioning billable infrastructure.

The initial planning estimate for continuous staging operation is approximately USD 190–210 or more per month, assuming the proposed MySQL capacity, the minimum API and frontend task counts, one zonal NAT gateway, an ALB, monitoring, and modest traffic. Confirm regional rates, actual usage assumptions, and the approved budget before creating resources. The remaining USD 99 credit was reported on 2026-12-23.

Pricing references include [AWS Fargate](https://aws.amazon.com/fargate/pricing/), [Amazon VPC](https://aws.amazon.com/vpc/pricing/), [Elastic Load Balancing](https://aws.amazon.com/elasticloadbalancing/pricing/), and [Amazon CloudWatch](https://aws.amazon.com/cloudwatch/pricing/).

| Cost item | Configuration | Estimated monthly cost | Actual cost |
|---|---|---|---|
| Fargate | API, frontend, and MySQL tasks | Pending | Pending |
| NAT gateway | One zonal gateway | Pending | Pending |
| Application Load Balancer | Two public AZs | Pending | Pending |
| Public IPv4 addresses | ALB and NAT | Pending | Pending |
| EFS and backups | Usage-based storage and retention | Pending | Pending |
| ECR and Secrets Manager | Private repositories and secrets | Pending | Pending |
| CloudWatch and SNS | Logs, metrics, alarms, notifications | Pending | Pending |
| Route 53 and Cloud Map | Public and private DNS | Pending | Pending |

## Manual cleanup checklist

Confirm the required backup retention and data retention decisions before destructive cleanup.

1. Disable deployments, scheduled operations, and autoscaling.
2. Stop standalone tasks and delete ECS services.
3. Detach and remove the ALB and target groups, public DNS alias, and staging ACM certificate.
4. Remove the ECS cluster and Cloud Map registrations and namespaces.
5. Remove project-specific backup selections, access points, mount targets, and EFS after data retention is confirmed.
6. Remove ECR repositories, secrets, log groups, alarms, SNS, and project IAM roles and OIDC resources after checking dependencies.
7. Delete the NAT gateway, release its Elastic IP, remove routing and subnets, and delete the internet gateway and VPC.
8. Review the AWS resource inventory and billing page for remaining resources and charges.

## Resource inventory

| Order | Resource type | Name | ID or ARN | Region or AZ | Tags verified | Key settings | Estimated cost | Lifecycle status |
|---|---|---|---|---|---|---|---|---|
| | | | | | | | | |
