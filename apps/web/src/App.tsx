import { useEffect, useState } from 'react'

function App() {
  const [status, setStatus] = useState('Connecting...')

  useEffect(() => {
    fetch('/api/health')
      .then(response => {
        if (!response.ok) {
          throw new Error('Backend request failed')
        }

        return response.json()
      })
      .then(data => setStatus(data.status))
      .catch(() => setStatus('Connection failed'))
  }, [])

  return (
    <main>
      <h1>TeleNexus AI</h1>
      <h2>Telecom Network Operations Platform</h2>
      <p>Backend Status: {status}</p>
    </main>
  )
}

export default App