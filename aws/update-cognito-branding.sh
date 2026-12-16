#!/usr/bin/env bash
set -euo pipefail

if [[ $# -lt 3 || $# -gt 4 ]]; then
    echo "Usage: $0 <user-pool-id> <client-id> <image-path> [region]"
    exit 1
fi

USER_POOL_ID="$1"
CLIENT_ID="$2"
IMAGE="$3"
REGION="${4:-}"

if [[ ! -f "$IMAGE" ]]; then
    echo "Error: Image not found: $IMAGE"
    exit 1
fi

# Determine image extension
case "${IMAGE##*.}" in
    jpg|jpeg|JPG|JPEG) EXTENSION="JPEG" ;;
    png|PNG)           EXTENSION="PNG" ;;
    svg|SVG)           EXTENSION="SVG" ;;
    *)
        echo "Error: Unsupported image format: ${IMAGE##*.}"
        exit 1
        ;;
esac

AWS_ARGS=()
if [[ -n "$REGION" ]]; then
    AWS_ARGS=(--region "$REGION")
fi

# Find branding ID
BRANDING_ID=$(aws cognito-idp describe-managed-login-branding-by-client \
    --user-pool-id "$USER_POOL_ID" \
    --client-id "$CLIENT_ID" \
    --query 'ManagedLoginBranding.ManagedLoginBrandingId' \
    --output text \
    "${AWS_ARGS[@]+"${AWS_ARGS[@]}"}")

if [[ -z "$BRANDING_ID" || "$BRANDING_ID" == "None" ]]; then
    echo "Error: No managed login branding found for client $CLIENT_ID"
    exit 1
fi

echo "Updating branding $BRANDING_ID..."

# Generate request JSON
jq -n \
    --arg bytes "$(base64 < "$IMAGE" | tr -d '\n')" \
    --arg extension "$EXTENSION" \
    '{
        UseCognitoProvidedValues: false,
        Settings: {
            categories: {
                global: {
                    colorSchemeMode: "DYNAMIC"
                }
            },
            components: {
                primaryButton: {
                    darkMode: {
                        defaults: {
                            backgroundColor: "9333eaff"
                        },
                        hover: {
                            backgroundColor: "9333eaff"
                        },
                        active: {
                            backgroundColor: "9333eaff"
                        }
                    },
                    lightMode: {
                        defaults: {
                            backgroundColor: "9333eaff"
                        },
                        hover: {
                            backgroundColor: "9333eaff"
                        },
                        active: {
                            backgroundColor: "9333eaff"
                        }
                    }
                }
            },
           componentClasses: {
               link: {
                   darkMode: {
                       defaults: { textColor: "9333eaff" },
                       hover: { textColor: "9333eaff" }
                   },
                   lightMode: {
                       defaults: { textColor: "9333eaff" },
                       hover: { textColor: "9333eaff" }
                   }
               }
           }
        },
        Assets: [
            {
                Category: "PAGE_BACKGROUND",
                ColorMode: "DARK",
                Extension: $extension,
                Bytes: $bytes
            },
            {
                Category: "PAGE_BACKGROUND",
                ColorMode: "LIGHT",
                Extension: $extension,
                Bytes: $bytes
            }
        ]
    }' > /tmp/cognito-branding.json

# Update branding
aws cognito-idp update-managed-login-branding \
    --user-pool-id "$USER_POOL_ID" \
    --managed-login-branding-id "$BRANDING_ID" \
    --cli-input-json file:///tmp/cognito-branding.json \
    --no-cli-pager \
    "${AWS_ARGS[@]+"${AWS_ARGS[@]}"}"

echo "Managed login background updated successfully."

#rm /tmp/cognito-branding.json
echo "Cleaned up temporary files."
