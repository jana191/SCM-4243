# Deployment Evidence – SCM-4243

## Latest recorded successful deployment

- Date: 15 December 2026
- Pipeline log: [Evidence/pipeline/deploy-20261215T200923Z.log](Evidence/pipeline/deploy-20261215T200923Z.log)

The saved pipeline run records:

- Automated .NET tests completed successfully.
- Docker images built:
  - `scm-4243-rental-credits-service:1.0`
  - `scm-4243-rental-service:1.0`
- Both images loaded into Minikube.
- Kubernetes namespace `scm-4243` created.
- Kubernetes Secret `rental-jwt` created from the external JWT key file.
- Both Kubernetes Deployments and their ClusterIP Services applied.
- Both Deployments completed their rollout successfully.
- Final status showed one available replica for each Deployment and the new Pods in `Running` / `Ready` state.

## Screenshots and detailed evidence

The pipeline log above is the detailed deployment record. Other application and security evidence is stored under:

- [Evidence/API](Evidence/API)
- [Evidence/Security](Evidence/Security)
- [Evidence/testing](Evidence/testing)
- [Evidence/networking](Evidence/networking)

## Scope

This file indexes the deployment evidence already committed to the repository. It does not claim that the incomplete networking diagnostics are a separate successful DNS or ClusterIP connectivity test.
