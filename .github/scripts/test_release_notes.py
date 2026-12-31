import io
import json
import unittest
from unittest.mock import patch

import release_notes as notes


def response(text):
    return json.dumps(dict(breaking=[], features=[text], improvements=[], fixes=[]))


class ReleaseNotesTests(unittest.TestCase):
    def test_api_names_render_as_inline_code(self):
        for name in ("GetAsync<T>", "IStorageContext.GetAsync<T>()", "Map<TKey, TValue>"):
            for value in (name, f"`{name}`"):
                with self.subTest(value=value):
                    self.assertEqual(notes.format_item(f"Added {value}."), f"Added `{name}`.")
        self.assertEqual(notes.format_item("Use `GetAsync` now."), "Use `GetAsync` now.")

    def test_rejects_unsafe_content_even_after_valid_api_name(self):
        for text in ("<script>", "<T>", "a\nb", "```", "`not code`", "[link]", "@name",
                     "HTTPS://example.org", "abcdef12", "GetAsync<T onclick=x>"):
            with self.subTest(text=text), self.assertRaises(ValueError):
                notes.format_item(f"Use GetAsync<T> with {text}.")

    @patch.object(notes, "generate_notes")
    def test_valid_notes_need_one_call(self, generate):
        generate.return_value = response("Added GetAsync<T>.")
        self.assertIn("Added `GetAsync<T>`.", notes.validated_notes("prompt", "6.4.1"))
        generate.assert_called_once_with("prompt")

    @patch.object(notes, "generate_notes")
    def test_invalid_notes_are_retried_without_echoing_content(self, generate):
        for invalid in ("not JSON", "{}", response("Do not disclose @private.")):
            generate.reset_mock()
            generate.side_effect = [invalid, response("Added GetAsync.")]
            with patch("sys.stderr", new_callable=io.StringIO) as log:
                result = notes.validated_notes("prompt", "6.4.1")
            self.assertIn("Added GetAsync.", result)
            self.assertEqual(generate.call_count, 2)
            retry = generate.call_args.args[0]
            self.assertIn("prompt", retry)
            self.assertNotIn("@private", retry + log.getvalue() + result)

    @patch.object(notes, "generate_notes")
    def test_second_failure_stops_release(self, generate):
        generate.return_value = response("Invalid <html>.")
        with patch("sys.stderr", io.StringIO()), self.assertRaises(ValueError):
            notes.validated_notes("prompt", "6.4.1")
        self.assertEqual(generate.call_count, 2)

    @patch.object(notes, "generate_notes")
    def test_api_failure_is_not_retried(self, generate):
        generate.side_effect = RuntimeError("API unavailable")
        with self.assertRaises(RuntimeError):
            notes.validated_notes("prompt", "6.4.1")
        generate.assert_called_once_with("prompt")
