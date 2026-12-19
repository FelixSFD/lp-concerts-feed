# How to deploy to AWS

The deployment is split into different stacks that depend on each other. The number in the filename defines the order.
We don't have to update all stacks every time, so not all files will be used when deploying via GitHub.

## Prerequisites:

Before deploying the first stack, a Hosted Zone for the domain name needs to be added in Route53 manually.
This domain name is the `BaseDomainName` for the stacks. At the moment, 2 DNS names will be used:

* `[BaseDomainName].`: This is where the frontend will be available
* `api.[BaseDomainName]`: The domain to connect to the API

After creating the hosted zone, copy the ID, as this will be used in some of the following stacks.

The stacks use a parameter called `BaseProductName`. This will be tre prefix of exported resources and should be the same for all stacks of one single installation.


## General process

To deploy a stack, first build the deployment using this command: `sam build -t [Deployment file]`

After that, run this command to deploy it and enter the parameters for the first time: `sam deploy --guided`

If you saved the configuration, use this command for _further updates_ to the stack: `sam deploy --config-file [saved toml file]`

## Deployments

### SSL Certificates

The first stack that needs to be deployed is `01-certificates-deployment.yaml`. This stack **must be deployed in _us-east-1_!**
It contains the certificate used by the API Gateway and CloudFront.

After deploying this, make sure to copy the ARN of the generated certificate.

### Email

`03-ses-deployment.yaml` creates an SES domain identity and its Easy DKIM records in the Route 53 hosted zone. Deploy it in the same AWS account and region as the backend (`eu-central-1` in GitHub Actions), before `05-backend-deployment.yaml`. It exports the identity ARN for the backend stack. Check for an existing identity or conflicting DNS records before deploying; CloudFormation cannot automatically take ownership of resources managed elsewhere.

The Cognito switch to SES is a separate, opt-in step:

1. Deploy the SES stack with the correct `BaseProductName`, `RootDomain`, and `HostedZoneId`. Leave `EnableCognitoSesEmail` set to `false` in the backend.
2. Wait until SES verifies the domain and DKIM records. Check the identity in the SES console or with `aws sesv2 get-email-identity --email-identity <RootDomain> --region eu-central-1`.
3. Confirm SES production access and adequate sending limits in that region. An SES sandbox account cannot send to unverified recipients. Request production access if necessary.
4. Set the GitHub environment variable `ENABLE_COGNITO_SES_EMAIL` to `true` and redeploy the backend, or set the CloudFormation parameter `EnableCognitoSesEmail` to `true` for a manual deployment. Cognito then sends from `LP Concert Calendar <no-reply@<RootDomain>>` using SES; SES charges apply.
5. In a suitable test environment, verify that signup, email address verification, and password reset emails arrive with a usable code. Cognito uses the same branded code template for all three.

The code email is defined in `ses_templates/verification-message.yaml` and included by the backend template. Rebuild and redeploy the backend stack after changing it so SAM packages the updated snippet.

Before switching an existing pool, check its deployed email configuration for out-of-band settings. To roll back, set the variable or parameter to `false` and redeploy the backend, then verify email delivery. Remove the backend's SES import before deleting or replacing the SES stack: CloudFormation prevents deleting or changing an export that another stack imports.


### Backend

`05-backend-deployment.yaml` contains the stack for the backend. This includes database, Cognito, the API gateway and Lambda functions.

_This stack will be deployed automatically in `develop` and `main` branches._


### Frontend

The frontend is an Angular application which will be hosted in a S3 bucket behind CloudFront.
The deployment `10-frontend-deployment.yaml` creates this bucket.
File upload is not handled by this and must be done after the deployment!

Example upload: `aws s3 sync ./dist/lp-calendar-web/browser s3://lpshows-test-web-frontend-bucket`


### CloudFront

The whole application runs behind two CloudFront distributions. One for S3 and one in front of the API Gateway.
With the deployment `20-cloudfront-deployment.yaml`, both distributions are created.

You will need the ARN of the previously generated certificate for this deployment. Make sure you deployed the certificate in `us-east-1`!
However, the CloudFront doesn't have to be in that zone. The restriction is just for the certificate.

#### Logging

To enable logging for the API in CloudFront, you need to deploy the stack `21-cloudfront-logging.yaml` in the `us-east-1` region. Other regions will NOT work!


### DNS Records

The hosted zone that was created manually doesn't contain the DNS entries to CloudFront yet as this requires CF and S3 to already be created.
With the deployment `30-dns-deployment.yaml`, all remaining DNS records are created and the application should now be accessible.


# Tagging

Resources in the stacks are tagged.
These are the tags used:

| TagKey      | Description                                                                                       | Possible values                  |
|-------------|---------------------------------------------------------------------------------------------------|----------------------------------|
| ProductName | Name of the application/product. This is the same across all stacks and installations of this app | `lpcalendar`                     |
| Stage       | Name of the system/stage                                                                          | `prod`, `test`, ...              |
| Category    | Type of resource                                                                                  | `storage`, `compute`, `api`, ... |

