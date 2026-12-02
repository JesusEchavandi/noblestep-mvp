import json
import unittest
from check_secrets import findings


class SecretChecks(unittest.TestCase):
    def test_reports_location_without_disclosing_secret(self):
        secret = 'example-' + 'A' * 48
        report = findings('.env', 'JWT_SECRET_KEY=' + secret)
        self.assertEqual(report, [('.env', 1, 'configured-credential:JWT_SECRET_KEY')])
        self.assertNotIn(secret, json.dumps(report))

    def test_environment_references_and_empty_configuration_are_allowed(self):
        self.assertEqual(findings('.env', 'MYSQL_PASSWORD=\nJWT_SECRET_KEY=${DEPLOY_JWT}\n'), [])
        self.assertEqual(findings('backend/appsettings.json', '{"JwtSettings":{"SecretKey":""}}'), [])

    def test_literal_tokens_are_detected_outside_configuration(self):
        token = 'eyJ' + 'a' * 20 + '.' + 'b' * 30 + '.' + 'c' * 30
        self.assertEqual(findings('src/example.ts', token)[0][2], 'literal-jwt')


if __name__ == '__main__': unittest.main()
