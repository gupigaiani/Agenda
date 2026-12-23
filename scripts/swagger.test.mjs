import assert from 'node:assert/strict'
import test from 'node:test'
import vm from 'node:vm'

const baseUrl = process.env.AGENDA_BASE_URL ?? 'http://localhost:8080'

test('Swagger initializes and obtains CSRF tokens for mutations', async () => {
  const response = await fetch(`${baseUrl}/swagger/index.js`)
  assert.equal(response.status, 200)
  const script = await response.text()
  let configuration
  let csrfRequests = 0
  const window = { location: { href: `${baseUrl}/swagger/index.html` } }
  const SwaggerUIBundle = Object.assign(
    config => {
      configuration = config
      return { initOAuth() {} }
    },
    { presets: { apis: {} } },
  )
  vm.runInNewContext(script, {
    window,
    URL,
    SwaggerUIBundle,
    SwaggerUIStandalonePreset: {},
    fetch: async (url, options) => {
      assert.equal(url, '/api/auth/csrf')
      assert.equal(options.credentials, 'same-origin')
      csrfRequests++
      return { ok: true, json: async () => ({ token: 'test-csrf-token' }) }
    },
  })
  // Executes the generated parser too, which can invalidate otherwise valid JS.
  window.onload()
  assert.ok(configuration, 'SwaggerUIBundle must be initialized')
  assert.equal(configuration.dom_id, '#swagger-ui')
  const definitionResponse = await fetch(configuration.urls[0].url)
  assert.equal(definitionResponse.status, 200)
  const definition = await definitionResponse.json()
  assert.ok(definition.paths['/api/contacts'])
  assert.ok(definition.paths['/api/auth/login'])
  const definitionRequest = { url: `${baseUrl}/swagger/v1/swagger.json` }
  assert.equal(await configuration.requestInterceptor(definitionRequest), definitionRequest)
  assert.equal(csrfRequests, 0)
  const query = { method: 'GET', headers: {} }
  assert.equal(await configuration.requestInterceptor(query), query)
  assert.equal(csrfRequests, 0)
  for (const method of ['POST', 'PUT', 'DELETE']) {
    const request = { method, headers: {} }
    assert.equal(await configuration.requestInterceptor(request), request)
    assert.equal(request.headers['X-CSRF-TOKEN'], 'test-csrf-token')
    assert.equal(request.credentials, 'same-origin')
  }
  assert.equal(csrfRequests, 3)
})
