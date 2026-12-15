#!/usr/bin/env bash

set -Eeuo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

LOG_DIR="$ROOT/Evidence/pipeline"
mkdir -p "$LOG_DIR"

LOG_FILE="$LOG_DIR/deploy-$(date -u +%Y%m%dT%H%M%SZ).log"

exec > >(tee -a "$LOG_FILE") 2>&1

trap 'status=$?; echo "PIPELINE FAILED at line $LINENO (exit $status)."; echo "Log: $LOG_FILE"; exit "$status"' ERR

CREDITS_IMAGE="scm-4243-rental-credits-service:1.0"
RENTAL_IMAGE="scm-4243-rental-service:1.0"
NAMESPACE="scm-4243"
JWT_KEY_FILE="$HOME/.scm-4243-jwt-key"

echo "===================================="
echo " SCM-4243 CI/CD PIPELINE"
echo "===================================="

echo "[1/7] Checking Git commit..."

git rev-parse --is-inside-work-tree >/dev/null
COMMIT_SHA="$(git rev-parse HEAD)"

git ls-files --error-unmatch scripts/deploy.sh >/dev/null 2>&1 || {
    echo "ERROR: Commit scripts/deploy.sh before running the pipeline."
    exit 1
}

git diff --quiet HEAD -- || {
    echo "ERROR: Commit tracked changes before running the pipeline."
    exit 1
}

echo "Commit: $COMMIT_SHA"

echo "[2/7] Checking required tools..."

for tool in dotnet docker minikube kubectl git; do
    command -v "$tool" >/dev/null || {
        echo "ERROR: $tool is not installed."
        exit 1
    }
done

test -s "$JWT_KEY_FILE" || {
    echo "ERROR: JWT signing key is missing."
    exit 1
}

echo "All required tools are available."

echo "[3/7] Running automated tests..."

dotnet test SCM-4243.slnx --configuration Release

echo "Tests passed."

echo "[4/7] Building Docker images..."

docker info >/dev/null

docker build \
    -f RentalCreditsService/Dockerfile \
    -t "$CREDITS_IMAGE" \
    .

docker build \
    -f RentalService/Dockerfile \
    -t "$RENTAL_IMAGE" \
    .

echo "Docker images built successfully."

echo "[5/7] Preparing Kubernetes..."

if ! minikube status >/dev/null 2>&1; then
    minikube start \
        --driver=docker \
        --cni=calico \
        --cpus=2 \
        --memory=3072 \
        --disk-size=20g
fi

kubectl config use-context minikube

# This Cloud Shell environment previously showed broken DNS and ClusterIP routing
# with Minikube's default CNI. Fail early instead of deploying into a known-bad
# network configuration.
CALICO_NAMESPACE="$(kubectl get daemonset calico-node --all-namespaces \
    -o jsonpath='{.items[0].metadata.namespace}' 2>/dev/null || true)"

if [[ -z "$CALICO_NAMESPACE" ]]; then
    echo "ERROR: The active Minikube cluster is not running Calico CNI."
    echo "Recreate the cluster with:"
    echo "  minikube delete"
    echo "  minikube start --driver=docker --cni=calico --cpus=2 --memory=3072 --disk-size=20g"
    exit 1
fi

echo "Calico node DaemonSet found in namespace: $CALICO_NAMESPACE"
kubectl rollout status daemonset/calico-node -n "$CALICO_NAMESPACE" --timeout=180s

minikube image load "$CREDITS_IMAGE"
minikube image load "$RENTAL_IMAGE"

echo "Images loaded into Minikube."

echo "[6/7] Applying Kubernetes configuration..."

kubectl apply -f k8s/namespace.yaml

kubectl create secret generic rental-jwt \
    --namespace "$NAMESPACE" \
    --from-file=Jwt__Key="$JWT_KEY_FILE" \
    --dry-run=client -o yaml | kubectl apply -f -

kubectl apply -f k8s/credits-deployment.yaml
kubectl apply -f k8s/credits-service.yaml

kubectl apply -f k8s/rental-deployment.yaml
kubectl apply -f k8s/rental-service.yaml

echo "[7/7] Restarting and verifying deployments..."

kubectl rollout restart deployment/rentalcreditsservice -n "$NAMESPACE"
kubectl rollout restart deployment/rentalservice -n "$NAMESPACE"

kubectl rollout status deployment/rentalcreditsservice \
    -n "$NAMESPACE" --timeout=240s

kubectl rollout status deployment/rentalservice \
    -n "$NAMESPACE" --timeout=240s

kubectl get pods,deployments,services -n "$NAMESPACE"

echo "===================================="
echo " PIPELINE COMPLETED SUCCESSFULLY"
echo " Commit: $COMMIT_SHA"
echo " Log: $LOG_FILE"
echo "===================================="
