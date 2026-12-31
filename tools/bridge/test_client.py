"""Local contract tests: python3 -m unittest discover -s tools/bridge -v."""

import io
import json
import os
import sys
import threading
import unittest
from contextlib import redirect_stderr, redirect_stdout
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

import client


class Handler(BaseHTTPRequestHandler):
    received = []

    def log_message(self, *args):
        pass

    def do_POST(self):
        payload = json.loads(self.rfile.read(int(self.headers['Content-Length'])))
        type(self).received.append((self.path, self.headers.get('X-Agent-Key'), payload))
        if self.path != '/api/bridge/briefs':
            self.send_error(404)
            return
        self.respond(201, self.receipt(payload))

    def receipt(self, payload):
        return {'id': 'aaaaaaaa-bbbb-4ccc-8ddd-eeeeeeeeeeee',
                'threadId': payload.get('threadId') or ('eeeeeeee-bbbb-4ccc-8ddd-eeeeeeeeeeee'),
                'sender': 'law', **payload}

    def respond(self, status, body=None):
        raw = json.dumps(body if body is not None else {'message': 'synthetic'}).encode()
        self.send_response(status)
        self.send_header('Content-Type', 'application/json')
        self.send_header('Content-Length', str(len(raw)))
        self.end_headers()
        self.wfile.write(raw)


class ClientTests(unittest.TestCase):
    def setUp(self):
        Handler.received = []
        self.patch(os.environ, LAW_BRIDGE_URL='http://127.0.0.1:1', LAW_AGENT_KEY='a' * 64)

    def patch(self, target, **values):
        for key, value in values.items():
            previous = target.get(key)
            target[key] = value
            def restore(key=key, previous=previous):
                if previous is None:
                    target.pop(key, None)
                else:
                    target[key] = previous
            self.addCleanup(restore)

    def serve(self, handler):
        server = ThreadingHTTPServer(('127.0.0.1', 0), handler)
        thread = threading.Thread(target=server.serve_forever, daemon=True)
        thread.start()
        self.addCleanup(server.server_close)
        self.addCleanup(thread.join, 5)
        return f'http://127.0.0.1:{server.server_port}'

    def test_send_and_validation_without_network(self):
        url = self.serve(Handler)
        self.patch(os.environ, LAW_BRIDGE_URL=url)
        self.assertEqual(client.send('  question  ', 'tech')['summary'], '  question  ')
        self.assertEqual(Handler.received[0][2], {'summary': '  question  ', 'recipient': 'tech'})
        for summary in ['', ' ', 'x' * 2001, 'a\x00b', 'a\x1bb']:
            with self.subTest(summary=summary), self.assertRaises(client.BridgeError):
                client.send(summary)
        for thread_id in ['', 'not-a-uuid', '00000000-0000-0000-0000-000000000000']:
            with self.subTest(thread_id=thread_id), self.assertRaises(client.BridgeError):
                client.send('question', thread_id=thread_id)
        for invalid in ['', 'not-a-uuid', '../other']:
            with self.subTest(invalid=invalid), self.assertRaises(client.BridgeError):
                client.ack(invalid)
        self.assertEqual(len(Handler.received), 1)

    def test_forward_requires_explicit_shorter_summary_and_preserves_thread(self):
        class Relay(Handler):
            messages = []
            acknowledgements = []

            def do_POST(self):
                payload = json.loads(self.rfile.read(int(self.headers['Content-Length'])))
                receipt = self.receipt(payload)
                self.messages.append({**payload, **receipt})
                self.respond(201, receipt)

            def do_GET(self):
                if self.path != '/api/bridge/inbox':
                    self.send_error(404)
                    return
                original = type(self).messages[0]
                body = [{'id': original['id'], 'threadId': original['threadId'],
                         'sender': 'law', 'recipient': 'orchestrator', 'summary': 'original question'}]
                self.respond(200, body)

            def do_DELETE(self):
                type(self).acknowledgements.append(self.path)
                self.respond(204)

        url = self.serve(Relay)
        self.patch(os.environ, LAW_BRIDGE_URL=url)
        receipt = client.send('original question')
        with self.assertRaises(client.BridgeError):
            client.forward(receipt['id'], 'tech', '')
        self.assertEqual(len(Relay.messages), 1)
        result = client.forward(receipt['id'], 'tech', 'short summary')
        self.assertEqual(result['threadId'], Relay.messages[0]['threadId'])
        self.assertEqual(Relay.messages[-1]['recipient'], 'tech')
        self.assertEqual(Relay.acknowledgements, ['/api/bridge/inbox/' + result['id']])

    def test_receipt_and_key(self):
        url = self.serve(Handler)
        self.patch(os.environ, LAW_BRIDGE_URL=url)
        result = client.send('question')
        self.assertEqual(result['sender'], 'law')
        self.assertEqual(Handler.received[0][2], {'summary': 'question', 'recipient': 'orchestrator'})
        self.assertEqual(Handler.received[0][1], 'a' * 64)

    def test_error_does_not_leak_response_or_key(self):
        class Failure(Handler):
            def do_POST(self):
                self.respond(403, {'message': 'synthetic-private-detail'})
        url = self.serve(Failure)
        self.patch(os.environ, LAW_BRIDGE_URL=url)
        with self.assertRaises(client.BridgeError) as error:
            client.send('question')
        self.assertNotIn('synthetic-private-detail', str(error.exception))
        self.assertNotIn('a' * 64, str(error.exception))

    def test_cli_reads_stdin_and_hides_errors(self):
        argv = sys.argv
        stdin = sys.stdin
        try:
            sys.argv = ['bridge', 'send']
            sys.stdin = io.StringIO('question')
            with redirect_stdout(io.StringIO()), redirect_stderr(io.StringIO()) as errors:
                result = client.main()
            self.assertEqual(result, 1)
            self.assertNotIn('a' * 64, errors.getvalue())
        finally:
            sys.argv = argv
            sys.stdin = stdin


if __name__ == '__main__':
    unittest.main()
