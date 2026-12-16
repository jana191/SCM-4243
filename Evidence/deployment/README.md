# Kubernetes Deployment Evidence

## Recorded deployment

- Date/time: 2026-12-15 20:09:23 UTC
- Repository branch: `final-audit-fixes`
- Source commit recorded by the pipeline: `67c4cd89cd87ed4501b0f1a09432c7004a47d298`
- Full execution log: [`Evidence/pipeline/deploy-20261215T200923Z.log`](../pipeline/deploy-20261215T200923Z.log)

## What the recorded run confirms

The automated deployment script completed successfully and recorded the following:

1. Automated .NET tests completed successfully.
2. Docker images were built:
   - `scm-4243-rental-credits-service:1.0`
   - `scm-4243-rental-service:1.0`
3. Both images were loaded into Minikube.
4. Kubernetes namespace `scm-4243` was created.
5. Kubernetes Secret `rental-jwt` was created from the external JWT key file.
6. Both Deployments and both ClusterIP Services were applied.
7. Both Deployments reported a successful rollout.
8. Final Deployment status reported one desired and one available replica for each service; the new Pods were Running and Ready.

## Related application-level evidence

The successful rollout log demonstrates deployment and readiness; it does not by itself prove every application request path. The following existing evidence records application-level behaviour:

- REST create returned HTTP 201: [`rental-create-success.txt`](../testing/rental-create-success.txt)
- SOAP availability changed from 4263 to 4262 after the one-credit reservation: [`capacity-before.txt`](../testing/capacity-before.txt), [`capacity-after.txt`](../testing/capacity-after.txt)
- REST CRUD and corresponding capacity changes: [`rest-crud.txt`](../testing/rest-crud.txt)
- gRPC-unavailable handling and recovery: [`grpc-failure.txt`](../testing/grpc-failure.txt)

## Scope note

This is a deployment record from the saved pipeline log, not a newly executed deployment. The networking diagnostics under `Evidence/networking/` are incomplete and should not be presented as a separate successful DNS/ClusterIP diagnostic.
