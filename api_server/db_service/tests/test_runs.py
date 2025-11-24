from fastapi.testclient import TestClient
from main import app

client = TestClient(app)


def test_get_runs_list_empty_or_list():
    resp = client.get("/runs/?skip=0&limit=10")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert isinstance(data, list)
